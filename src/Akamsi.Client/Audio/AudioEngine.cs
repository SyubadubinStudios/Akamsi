using System.Diagnostics;
using System.Numerics;
using Akamsi.Core;
using Raylib_cs;

namespace Akamsi.Client.Audio;

/// <summary>
/// 100% offline Raylib/miniaudio sound engine for Akamsi. Loads optional creator/user audio files from
/// <c>assets/audio/{id}.wav|.ogg</c> and falls back seamlessly to <see cref="SoundSynth"/> in-memory PCM synthesis.
/// Supports polyphonic one-shot pools, 3D stereo panning + distance attenuation, and click-free dual-voice loops.
/// </summary>
public static class AudioEngine
{
    private const int OneShotVoices = 4;

    private sealed class OneShotBank
    {
        public Sound Base;
        public Sound[] Aliases = [];
        public int Next;
    }

    private sealed class LoopChannel
    {
        public Sound Base;
        public Sound VoiceA;
        public Sound VoiceB;
        public float Duration;
        public float Overlap;
        public float Phase;
        public bool UseB;
        public bool Active;
        public float TargetVol;
        public float CurrentVol;
        public float TargetPan = 0.5f;
        public float CurrentPan = 0.5f;
        public float Pitch = 1f;
    }

    private static readonly Dictionary<string, OneShotBank> s_sfx = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, LoopChannel> s_loops = new(StringComparer.OrdinalIgnoreCase);
    private static bool s_initialized;
    private static bool s_ready;
    private static float s_masterVolume = 0.80f;

    public static bool IsReady => s_ready;

    public static float MasterVolume
    {
        get => s_masterVolume;
        set
        {
            s_masterVolume = Math.Clamp(value, 0f, 1f);
            if (s_ready) Raylib.SetMasterVolume(s_masterVolume);
        }
    }

    /// <summary>Initializes the audio device and builds the offline sound bank. Safe no-op in headless/automated mode.</summary>
    public static void Initialize(bool automated)
    {
        if (s_initialized) return;
        s_initialized = true;
        if (automated)
        {
            Log.Info("Audio", "Automated mode: skipping audio device init (offline DSP synthesizer still available).");
            return;
        }
        try
        {
            Raylib.InitAudioDevice();
            if (!Raylib.IsAudioDeviceReady())
            {
                Log.Warn("Audio", "Audio device not ready; continuing silently.");
                return;
            }
            s_ready = true;
            Raylib.SetMasterVolume(s_masterVolume);
            var sw = Stopwatch.StartNew();
            LoadBank();
            sw.Stop();
            Log.Info("Audio", $"Offline sound engine ready: {s_loops.Count} ambient/world loops, {s_sfx.Count} SFX banks in {sw.ElapsedMilliseconds} ms.");
        }
        catch (Exception ex)
        {
            Log.Warn("Audio", $"Audio init failed ({ex.Message}); continuing silently.");
            s_ready = false;
        }
    }

    private static void LoadBank()
    {
        string audioDir = Path.Combine(AkamsiPaths.AssetRoot, "audio");
        var clips = SoundSynth.BuildAll();
        foreach (var clip in clips)
        {
            Sound snd = default;
            float dur = clip.DurationSec;
            bool loadedCustom = false;

            // Optional custom override slot (e.g. recorded Adhan, Talbiyah, or voice clips in assets/audio/)
            if (Directory.Exists(audioDir))
            {
                foreach (var ext in new[] { ".wav", ".ogg", ".mp3" })
                {
                    string path = Path.Combine(audioDir, clip.Id + ext);
                    if (!File.Exists(path)) continue;
                    var w = Raylib.LoadWave(path);
                    if (w.SampleCount > 0 && w.SampleRate > 0)
                    {
                        dur = (float)w.SampleCount / w.SampleRate;
                        snd = Raylib.LoadSoundFromWave(w);
                        Raylib.UnloadWave(w);
                        loadedCustom = true;
                        break;
                    }
                }
            }

            if (!loadedCustom)
            {
                var wave = Raylib.LoadWaveFromMemory(".wav", clip.WavBytes);
                snd = Raylib.LoadSoundFromWave(wave);
                Raylib.UnloadWave(wave);
            }

            if (clip.IsLoop)
            {
                s_loops[clip.Id] = new LoopChannel
                {
                    Base = snd,
                    VoiceA = Raylib.LoadSoundAlias(snd),
                    VoiceB = Raylib.LoadSoundAlias(snd),
                    Duration = MathF.Max(1.0f, dur),
                    Overlap = MathF.Min(SoundSynth.LoopCrossfadeSec, dur * 0.35f),
                };
            }
            else
            {
                var aliases = new Sound[OneShotVoices];
                for (int i = 0; i < OneShotVoices; i++) aliases[i] = Raylib.LoadSoundAlias(snd);
                s_sfx[clip.Id] = new OneShotBank { Base = snd, Aliases = aliases };
            }
        }
    }

    /// <summary>Plays a 2D/UI or stereo sound effect.</summary>
    public static void Play(string id, float volume = 1f, float pitch = 1f, float pan = 0.5f)
    {
        if (!s_ready || s_masterVolume <= 0.001f || volume <= 0.001f) return;
        if (!s_sfx.TryGetValue(id, out var bank) || bank.Aliases.Length == 0) return;
        var voice = bank.Aliases[bank.Next];
        bank.Next = (bank.Next + 1) % bank.Aliases.Length;
        Raylib.SetSoundVolume(voice, Math.Clamp(volume, 0f, 1f));
        Raylib.SetSoundPitch(voice, Math.Clamp(pitch, 0.5f, 2.0f));
        Raylib.SetSoundPan(voice, Math.Clamp(pan, 0.05f, 0.95f));
        Raylib.PlaySound(voice);
    }

    /// <summary>Plays a 3D spatialized sound effect using distance attenuation and stereo ear panning.</summary>
    public static void PlaySpatial(string id, Vector3 sourcePos, Vector3 listenerPos, Vector3 listenerRight, float volume = 1f, float pitch = 1f, float maxDist = 45f)
    {
        if (!s_ready || s_masterVolume <= 0.001f) return;
        var delta = sourcePos - listenerPos;
        float dist = delta.Length();
        if (dist >= maxDist) return;
        float atten = 1f - Math.Clamp(dist / maxDist, 0f, 1f);
        atten = atten * atten;
        float finalVol = volume * atten;
        if (finalVol <= 0.005f) return;
        float pan = ComputePan(delta, dist, listenerRight);
        Play(id, finalVol, pitch, pan);
    }

    /// <summary>Computes Raylib stereo pan (0.5 = center, 1.0 = left ear, 0.0 = right ear).</summary>
    public static float ComputePan(Vector3 delta, float dist, Vector3 listenerRight)
    {
        if (dist < 0.25f) return 0.5f;
        float rightDot = Vector3.Dot(delta / dist, listenerRight);
        return Math.Clamp(0.5f - rightDot * 0.42f, 0.08f, 0.92f);
    }

    /// <summary>Resets all ambient/world loop targets to zero before a frame's soundscape mixing pass.</summary>
    public static void ClearLoopTargets()
    {
        foreach (var ch in s_loops.Values)
        {
            ch.TargetVol = 0f;
            ch.TargetPan = 0.5f;
            ch.Pitch = 1f;
        }
    }

    /// <summary>Sets desired target volume, pan, and pitch for a seamless ambient or world emitter loop.</summary>
    public static void SetLoop(string id, float volume, float pan = 0.5f, float pitch = 1f)
    {
        if (!s_loops.TryGetValue(id, out var ch)) return;
        if (volume > ch.TargetVol)
        {
            ch.TargetVol = Math.Clamp(volume, 0f, 1f);
            ch.TargetPan = Math.Clamp(pan, 0.08f, 0.92f);
            ch.Pitch = Math.Clamp(pitch, 0.7f, 1.4f);
        }
    }

    /// <summary>Steps all dual-voice crossfade loops with smooth exponential damping.</summary>
    public static void Update(float dt)
    {
        if (!s_ready) return;
        float damp = MathX.Damp(4.5f, MathF.Min(dt, 0.1f));
        float panDamp = MathX.Damp(7.5f, MathF.Min(dt, 0.1f));

        foreach (var ch in s_loops.Values)
        {
            ch.CurrentVol = MathX.Lerp(ch.CurrentVol, ch.TargetVol, damp);
            ch.CurrentPan = MathX.Lerp(ch.CurrentPan, ch.TargetPan, panDamp);

            if (ch.CurrentVol < 0.0025f && ch.TargetVol < 0.0025f)
            {
                if (ch.Active)
                {
                    if (Raylib.IsSoundPlaying(ch.VoiceA)) Raylib.StopSound(ch.VoiceA);
                    if (Raylib.IsSoundPlaying(ch.VoiceB)) Raylib.StopSound(ch.VoiceB);
                    ch.Active = false;
                    ch.Phase = 0f;
                }
                ch.CurrentVol = 0f;
                continue;
            }

            float stepPeriod = MathF.Max(0.4f, (ch.Duration - ch.Overlap) / MathF.Max(0.5f, ch.Pitch));
            if (!ch.Active)
            {
                ch.Active = true;
                ch.Phase = 0f;
                ch.UseB = false;
                ApplyVoice(ch.VoiceA, ch.CurrentVol, ch.CurrentPan, ch.Pitch);
                Raylib.PlaySound(ch.VoiceA);
            }
            else
            {
                ch.Phase += dt;
                if (ch.Phase >= stepPeriod)
                {
                    ch.Phase -= stepPeriod;
                    ch.UseB = !ch.UseB;
                    var next = ch.UseB ? ch.VoiceB : ch.VoiceA;
                    ApplyVoice(next, ch.CurrentVol, ch.CurrentPan, ch.Pitch);
                    Raylib.PlaySound(next);
                }
                if (Raylib.IsSoundPlaying(ch.VoiceA)) ApplyVoice(ch.VoiceA, ch.CurrentVol, ch.CurrentPan, ch.Pitch);
                if (Raylib.IsSoundPlaying(ch.VoiceB)) ApplyVoice(ch.VoiceB, ch.CurrentVol, ch.CurrentPan, ch.Pitch);
            }
        }
    }

    private static void ApplyVoice(Sound voice, float vol, float pan, float pitch)
    {
        Raylib.SetSoundVolume(voice, vol);
        Raylib.SetSoundPan(voice, pan);
        Raylib.SetSoundPitch(voice, pitch);
    }

    /// <summary>Stops all active loops immediately (e.g. when returning to menu or shutting down).</summary>
    public static void StopAllLoops()
    {
        if (!s_ready) return;
        foreach (var ch in s_loops.Values)
        {
            if (Raylib.IsSoundPlaying(ch.VoiceA)) Raylib.StopSound(ch.VoiceA);
            if (Raylib.IsSoundPlaying(ch.VoiceB)) Raylib.StopSound(ch.VoiceB);
            ch.Active = false;
            ch.CurrentVol = 0f;
            ch.TargetVol = 0f;
            ch.Phase = 0f;
        }
    }

    /// <summary>Unloads all sounds and closes the audio device cleanly.</summary>
    public static void Shutdown()
    {
        if (!s_initialized) return;
        if (s_ready)
        {
            StopAllLoops();
            foreach (var ch in s_loops.Values)
            {
                Raylib.UnloadSoundAlias(ch.VoiceA);
                Raylib.UnloadSoundAlias(ch.VoiceB);
                Raylib.UnloadSound(ch.Base);
            }
            foreach (var bank in s_sfx.Values)
            {
                foreach (var a in bank.Aliases) Raylib.UnloadSoundAlias(a);
                Raylib.UnloadSound(bank.Base);
            }
            s_loops.Clear();
            s_sfx.Clear();
            Raylib.CloseAudioDevice();
            s_ready = false;
        }
        s_initialized = false;
    }

    /// <summary>
    /// Headless-safe offline audio self-test: synthesizes every clip and checks RIFF/WAVE integrity,
    /// non-silence, finite energy, and zero-clipping. Returns (clipCount, totalBytes, elapsedMs).
    /// </summary>
    public static (int ClipCount, long TotalBytes, long ElapsedMs) SelfTestSynthesizer()
    {
        var sw = Stopwatch.StartNew();
        var clips = SoundSynth.BuildAll();
        long totalBytes = 0;
        foreach (var c in clips)
        {
            if (c.WavBytes.Length < 48) throw new InvalidOperationException($"Audio clip '{c.Id}' WAV too short.");
            if (c.WavBytes[0] != (byte)'R' || c.WavBytes[1] != (byte)'I' || c.WavBytes[8] != (byte)'W' || c.WavBytes[9] != (byte)'A')
                throw new InvalidOperationException($"Audio clip '{c.Id}' invalid RIFF/WAVE header.");
            int sampleCount = (c.WavBytes.Length - 44) / 2;
            double sumSq = 0;
            int peak = 0;
            for (int i = 44; i + 1 < c.WavBytes.Length; i += 2)
            {
                short s = (short)(c.WavBytes[i] | (c.WavBytes[i + 1] << 8));
                int a = Math.Abs((int)s);
                if (a > peak) peak = a;
                sumSq += (double)s * s;
            }
            double rms = Math.Sqrt(sumSq / Math.Max(1, sampleCount)) / 32768.0;
            if (rms < 0.001) throw new InvalidOperationException($"Audio clip '{c.Id}' is silent (RMS={rms:F5}).");
            if (peak > 32767) throw new InvalidOperationException($"Audio clip '{c.Id}' clipped.");
            totalBytes += c.WavBytes.Length;
        }
        sw.Stop();
        return (clips.Count, totalBytes, sw.ElapsedMilliseconds);
    }
}
