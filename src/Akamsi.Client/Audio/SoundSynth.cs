using System.Text;

namespace Akamsi.Client.Audio;

/// <summary>
/// 100% offline DSP synthesizer generating realistic ambient soundscapes, spatial world emitters,
/// surface-aware footsteps, respectful Manasik Hajj/Umrah audio, and gameplay/UI SFX directly into
/// standard 16-bit PCM WAV buffers in memory. Zero external files or network keys required.
/// </summary>
public static class SoundSynth
{
    public const int SampleRate = 32000;
    public const float LoopCrossfadeSec = 0.8f;

    public readonly record struct SynthClip(string Id, byte[] WavBytes, float DurationSec, int Channels, bool IsLoop);

    /// <summary>All built-in sound definitions synthesized in parallel across CPU cores (~250ms).</summary>
    public static IReadOnlyList<SynthClip> BuildAll()
    {
        Func<SynthClip>[] jobs =
        [
            // ---- Ambient stereo loops (crossfade-ready for dual-voice gapless playback)
            () => MakeLoop("amb_haram_crowd", 8.0f, GenHaramCrowd),
            () => MakeLoop("amb_desert_wind", 8.0f, GenDesertWind),
            () => MakeLoop("amb_miqat_garden", 9.0f, GenMiqatGarden),
            () => MakeLoop("amb_night_desert", 8.0f, GenNightDesert),
            () => MakeLoop("amb_jamarat_hall", 8.0f, GenJamaratHall),
            () => MakeLoop("amb_kampung_day", 8.5f, GenKampungDay),
            () => MakeLoop("amb_kampung_night", 8.5f, GenKampungNight),
            () => MakeLoop("amb_rain", 6.5f, GenRain),

            // ---- Spatial 3D world emitter loops (mono so SetSoundPan pans accurately)
            () => MakeMonoLoop("loop_misting", 4.5f, GenMistingFan),
            () => MakeMonoLoop("loop_bus_idle", 4.0f, GenBusIdle),
            () => MakeMonoLoop("loop_water_flow", 4.5f, GenWaterFlow),
            () => MakeMonoLoop("loop_zamzam", 4.5f, GenZamzamCooler),
            () => MakeMonoLoop("loop_tent_flutter", 5.0f, GenTentFlutter),
            () => MakeMonoLoop("loop_fire", 4.0f, GenTorchFire),
            () => MakeMonoLoop("loop_water_pond", 5.0f, GenPondWater),

            // ---- Surface-aware footsteps (mono)
            () => MakeMono("step_marble", 0.22f, GenStepMarble),
            () => MakeMono("step_sand", 0.26f, GenStepSand),
            () => MakeMono("step_road", 0.18f, GenStepRoad),
            () => MakeMono("step_grass", 0.24f, GenStepGrass),

            // ---- Manasik Haji & Umrah rites
            () => MakeStereo("manasik_adzan", 7.2f, GenManasikAdzan),
            () => MakeStereo("manasik_talbiyah", 4.2f, GenManasikTalbiyah),
            () => MakeStereo("manasik_lap", 2.2f, GenManasikLap),
            () => MakeStereo("manasik_doa", 3.4f, GenManasikDoa),
            () => MakeStereo("manasik_complete", 4.0f, GenManasikComplete),
            () => MakeMono("manasik_wudhu", 2.4f, GenManasikWudhu),
            () => MakeMono("manasik_zamzam", 1.9f, GenManasikZamzam),
            () => MakeMono("manasik_pebble_pick", 0.65f, GenManasikPebblePick),
            () => MakeMono("manasik_throw", 0.34f, GenManasikThrow),
            () => MakeMono("manasik_pebble_hit", 0.95f, GenManasikPebbleHit),
            () => MakeMono("manasik_tahallul", 0.85f, GenManasikTahallul),
            () => MakeStereo("manasik_bus", 2.6f, GenManasikBus),
            () => MakeMono("manasik_heat_warn", 0.95f, GenHeatWarn),

            // ---- General gameplay, Kampung Chaos, Malam Jumat & UI
            () => MakeMono("sfx_pickup", 0.35f, GenPickup),
            () => MakeStereo("sfx_quest", 2.1f, GenQuestComplete),
            () => MakeMono("sfx_toast", 0.28f, GenToast),
            () => MakeMono("sfx_ui_click", 0.08f, GenUiClick),
            () => MakeMono("sfx_whistle", 0.95f, GenWhistle),
            () => MakeStereo("sfx_goal", 2.2f, GenGoal),
            () => MakeMono("sfx_bakso_clink", 0.90f, GenBaksoClink),
            () => MakeMono("sfx_flashlight", 0.12f, GenFlashlight),
            () => MakeStereo("sfx_scare", 2.5f, GenScare),
            () => MakeMono("sfx_ghost_stun", 0.75f, GenGhostStun),
            () => MakeMono("sfx_ghost_whisper", 1.8f, GenGhostWhisper),
            () => MakeMono("sfx_pocong_hop", 0.32f, GenPocongHop),
            () => MakeMono("sfx_voice_npc", 0.22f, GenVoiceNpc),
        ];
        var results = new SynthClip[jobs.Length];
        Parallel.For(0, jobs.Length, i => results[i] = jobs[i]());
        return results;
    }

    // =====================================================================
    // Builders & WAV Encoder
    // =====================================================================

    private static SynthClip MakeLoop(string id, float durationSec, Action<float[], float[], DspRng> gen)
    {
        int n = (int)(durationSec * SampleRate);
        int xf = (int)(LoopCrossfadeSec * SampleRate);
        var l = new float[n + xf];
        var r = new float[n + xf];
        gen(l, r, new DspRng(HashId(id)));
        var fl = new float[n];
        var fr = new float[n];
        // Blend tail onto head for seamless texture continuity, then equal-power window for dual-voice looping
        for (int i = 0; i < n; i++)
        {
            fl[i] = l[i];
            fr[i] = r[i];
        }
        for (int i = 0; i < xf; i++)
        {
            float t = (float)i / xf;
            float fadeIn = MathF.Sin(t * MathF.PI * 0.5f);
            float fadeOut = MathF.Cos(t * MathF.PI * 0.5f);
            fl[i] = fl[i] * fadeIn + l[n + i] * fadeOut;
            fr[i] = fr[i] * fadeIn + r[n + i] * fadeOut;
        }
        NormalizePeak(fl, fr, 0.82f);
        ApplyLoopEnvelope(fl, xf);
        ApplyLoopEnvelope(fr, xf);
        return new SynthClip(id, EncodeWavStereo(fl, fr), durationSec, 2, true);
    }

    private static SynthClip MakeMonoLoop(string id, float durationSec, Action<float[], DspRng> gen)
    {
        int n = (int)(durationSec * SampleRate);
        int xf = (int)(LoopCrossfadeSec * SampleRate);
        var buf = new float[n + xf];
        gen(buf, new DspRng(HashId(id)));
        var outBuf = new float[n];
        Array.Copy(buf, outBuf, n);
        for (int i = 0; i < xf; i++)
        {
            float t = (float)i / xf;
            outBuf[i] = outBuf[i] * MathF.Sin(t * MathF.PI * 0.5f) + buf[n + i] * MathF.Cos(t * MathF.PI * 0.5f);
        }
        NormalizePeak(outBuf, 0.82f);
        ApplyLoopEnvelope(outBuf, xf);
        return new SynthClip(id, EncodeWavMono(outBuf), durationSec, 1, true);
    }

    private static SynthClip MakeStereo(string id, float durationSec, Action<float[], float[], DspRng> gen)
    {
        int n = (int)(durationSec * SampleRate);
        var l = new float[n];
        var r = new float[n];
        gen(l, r, new DspRng(HashId(id)));
        FadeEdges(l, 128, 640);
        FadeEdges(r, 128, 640);
        NormalizePeak(l, r, 0.88f);
        return new SynthClip(id, EncodeWavStereo(l, r), durationSec, 2, false);
    }

    private static SynthClip MakeMono(string id, float durationSec, Action<float[], DspRng> gen)
    {
        int n = (int)(durationSec * SampleRate);
        var b = new float[n];
        gen(b, new DspRng(HashId(id)));
        FadeEdges(b, 64, Math.Min(480, n / 6));
        NormalizePeak(b, 0.88f);
        return new SynthClip(id, EncodeWavMono(b), durationSec, 1, false);
    }

    private static void ApplyLoopEnvelope(float[] buf, int xf)
    {
        int n = buf.Length;
        int len = Math.Min(xf, n / 3);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / len;
            float w = MathF.Sin(t * MathF.PI * 0.5f);
            buf[i] *= w;
            buf[n - 1 - i] *= w;
        }
    }

    private static void FadeEdges(float[] buf, int fadeIn, int fadeOut)
    {
        int fi = Math.Min(fadeIn, buf.Length / 4);
        int fo = Math.Min(fadeOut, buf.Length / 2);
        for (int i = 0; i < fi; i++) buf[i] *= (float)i / fi;
        for (int i = 0; i < fo; i++) buf[buf.Length - 1 - i] *= (float)i / fo;
    }

    private static void NormalizePeak(float[] a, float targetPeak)
    {
        float peak = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            float v = MathF.Abs(a[i]);
            if (float.IsFinite(v) && v > peak) peak = v;
        }
        if (peak < 1e-6f) return;
        float g = MathF.Min(targetPeak / peak, 12f);
        for (int i = 0; i < a.Length; i++) a[i] = SoftClip(a[i] * g);
    }

    private static void NormalizePeak(float[] l, float[] r, float targetPeak)
    {
        float peak = 0f;
        for (int i = 0; i < l.Length; i++)
        {
            float vl = MathF.Abs(l[i]), vr = MathF.Abs(r[i]);
            if (float.IsFinite(vl) && vl > peak) peak = vl;
            if (float.IsFinite(vr) && vr > peak) peak = vr;
        }
        if (peak < 1e-6f) return;
        float g = MathF.Min(targetPeak / peak, 12f);
        for (int i = 0; i < l.Length; i++)
        {
            l[i] = SoftClip(l[i] * g);
            r[i] = SoftClip(r[i] * g);
        }
    }

    private static float SoftClip(float x)
    {
        if (!float.IsFinite(x)) return 0f;
        if (x > 0.92f) return 0.92f + 0.07f * MathF.Tanh((x - 0.92f) * 8f);
        if (x < -0.92f) return -0.92f + 0.07f * MathF.Tanh((x + 0.92f) * 8f);
        return x;
    }

    private static byte[] EncodeWavMono(float[] samples)
    {
        int dataBytes = samples.Length * 2;
        var wav = new byte[44 + dataBytes];
        WriteWavHeader(wav, 1, SampleRate, dataBytes);
        int o = 44;
        for (int i = 0; i < samples.Length; i++)
        {
            short s = (short)Math.Clamp(samples[i] * 32760f, -32767f, 32767f);
            wav[o++] = (byte)(s & 0xFF);
            wav[o++] = (byte)((s >> 8) & 0xFF);
        }
        return wav;
    }

    private static byte[] EncodeWavStereo(float[] left, float[] right)
    {
        int n = left.Length;
        int dataBytes = n * 4;
        var wav = new byte[44 + dataBytes];
        WriteWavHeader(wav, 2, SampleRate, dataBytes);
        int o = 44;
        for (int i = 0; i < n; i++)
        {
            short sl = (short)Math.Clamp(left[i] * 32760f, -32767f, 32767f);
            short sr = (short)Math.Clamp(right[i] * 32760f, -32767f, 32767f);
            wav[o++] = (byte)(sl & 0xFF);
            wav[o++] = (byte)((sl >> 8) & 0xFF);
            wav[o++] = (byte)(sr & 0xFF);
            wav[o++] = (byte)((sr >> 8) & 0xFF);
        }
        return wav;
    }

    private static void WriteWavHeader(byte[] w, short channels, int sr, int dataBytes)
    {
        Encoding.ASCII.GetBytes("RIFF").CopyTo(w, 0);
        BitConverter.TryWriteBytes(w.AsSpan(4, 4), 36 + dataBytes);
        Encoding.ASCII.GetBytes("WAVE").CopyTo(w, 8);
        Encoding.ASCII.GetBytes("fmt ").CopyTo(w, 12);
        BitConverter.TryWriteBytes(w.AsSpan(16, 4), 16);
        BitConverter.TryWriteBytes(w.AsSpan(20, 2), (short)1); // PCM
        BitConverter.TryWriteBytes(w.AsSpan(22, 2), channels);
        BitConverter.TryWriteBytes(w.AsSpan(24, 4), sr);
        BitConverter.TryWriteBytes(w.AsSpan(28, 4), sr * channels * 2);
        BitConverter.TryWriteBytes(w.AsSpan(32, 2), (short)(channels * 2));
        BitConverter.TryWriteBytes(w.AsSpan(34, 2), (short)16);
        Encoding.ASCII.GetBytes("data").CopyTo(w, 36);
        BitConverter.TryWriteBytes(w.AsSpan(40, 4), dataBytes);
    }

    private static ulong HashId(string id)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in id) { h ^= c; h *= 1099511628211UL; }
        return h | 1UL;
    }

    // =====================================================================
    // AMBIENT STEREO SOUNDSCAPES
    // =====================================================================

    /// <summary>
    /// Masjidil Haram atmosphere: warm reverberant ocean of thousands of pilgrims reciting softly
    /// across marble courtyards, gentle barefoot/sandal marble shuffle, and spacious sanctuary resonance.
    /// </summary>
    private static void GenHaramCrowd(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        // 6 independent vocal-formant pilgrim murmur beds panned across the courtyard
        (float F1, float F2, float Rate, float Pan, float Gain)[] beds =
        [
            (310f,  980f, 2.3f, 0.18f, 0.34f), // baritone left
            (360f, 1180f, 3.1f, 0.82f, 0.34f), // baritone right
            (460f, 1420f, 3.7f, 0.32f, 0.28f), // tenor mid-left
            (540f, 1680f, 4.1f, 0.68f, 0.25f), // alto mid-right
            (280f,  860f, 1.8f, 0.50f, 0.36f), // deep distant hall murmur center
            (620f, 1920f, 2.9f, 0.42f, 0.16f), // soft recitation consonant shimmer
        ];
        foreach (var b in beds)
        {
            var pink = new PinkNoise(rng.NextU64());
            var bp1 = Biquad.BandPass(b.F1, 3.2f);
            var bp2 = Biquad.BandPass(b.F2, 4.0f);
            float ph1 = rng.Range(0f, MathF.Tau), ph2 = rng.Range(0f, MathF.Tau);
            float lg = MathF.Cos(b.Pan * MathF.PI * 0.5f) * b.Gain;
            float rg = MathF.Sin(b.Pan * MathF.PI * 0.5f) * b.Gain;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float mod = 0.58f + 0.24f * MathF.Sin(t * b.Rate * MathF.Tau + ph1)
                                  + 0.18f * MathF.Sin(t * b.Rate * 0.43f * MathF.Tau + ph2);
                float src = pink.Next();
                float v = (bp1.Step(src) * 0.72f + bp2.Step(src) * 0.38f) * mod;
                l[i] += v * lg;
                r[i] += v * rg;
            }
        }
        // Subtle open-air marble sanctuary low air & soft footsteps rustle
        var airL = new PinkNoise(rng.NextU64());
        var airR = new PinkNoise(rng.NextU64());
        var lpAirL = Biquad.LowPass(260f, 0.7f);
        var lpAirR = Biquad.LowPass(260f, 0.7f);
        var shuffleF = Biquad.BandPass(2100f, 1.4f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float swell = 0.85f + 0.15f * MathF.Sin(t * 0.22f * MathF.Tau);
            l[i] += lpAirL.Step(airL.Next()) * 0.22f * swell;
            r[i] += lpAirR.Step(airR.Next()) * 0.22f * swell;
            float sh = shuffleF.Step(rng.White()) * 0.045f * (0.6f + 0.4f * MathF.Sin(t * 5.2f));
            l[i] += sh; r[i] += sh * 0.92f;
        }
        ApplyMarbleReverb(l, r, wet: 0.46f, decay: 0.78f);
    }

    /// <summary>Warm dry Arabian Hejaz desert breeze sweeping across Arafah & granite valleys.</summary>
    private static void GenDesertWind(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var bpLowL = Biquad.BandPass(240f, 1.3f);
        var bpLowR = Biquad.BandPass(265f, 1.3f);
        var bpHiL = Biquad.BandPass(880f, 1.8f);
        var bpHiR = Biquad.BandPass(940f, 1.8f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float gustL = 0.48f + 0.32f * MathF.Sin(t * 0.18f * MathF.Tau + 0.4f) + 0.20f * MathF.Sin(t * 0.41f * MathF.Tau);
            float gustR = 0.48f + 0.32f * MathF.Sin(t * 0.18f * MathF.Tau + 1.6f) + 0.20f * MathF.Sin(t * 0.37f * MathF.Tau + 0.9f);
            float sL = pL.Next(), sR = pR.Next();
            l[i] = (bpLowL.Step(sL) * 0.72f + bpHiL.Step(sL) * 0.22f) * gustL;
            r[i] = (bpLowR.Step(sR) * 0.72f + bpHiR.Step(sR) * 0.22f) * gustR;
        }
    }

    /// <summary>Miqat Dzulhulaifah (Bir Ali, Madinah): rustling date palm fronds, warm morning breeze & collared doves.</summary>
    private static void GenMiqatGarden(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var palmL = Biquad.BandPass(2600f, 1.1f);
        var palmR = Biquad.BandPass(2850f, 1.1f);
        var warmL = Biquad.LowPass(340f, 0.7f);
        var warmR = Biquad.LowPass(340f, 0.7f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float rustleL = 0.35f + 0.45f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 0.31f * MathF.Tau + 0.2f), 2f);
            float rustleR = 0.35f + 0.45f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 0.27f * MathF.Tau + 1.5f), 2f);
            float sL = pL.Next(), sR = pR.Next();
            l[i] = warmL.Step(sL) * 0.38f + palmL.Step(sL) * 0.16f * rustleL;
            r[i] = warmR.Step(sR) * 0.38f + palmR.Step(sR) * 0.16f * rustleR;
        }
        // Peaceful Madinah collared dove coos ("coo - COOO - coo") spaced naturally in stereo
        AddDoveCoo(l, r, startSec: 1.4f, pan: 0.26f, pitch: 1.00f, gain: 0.22f);
        AddDoveCoo(l, r, startSec: 5.3f, pan: 0.76f, pitch: 0.93f, gain: 0.16f);
        ApplyMarbleReverb(l, r, wet: 0.28f, decay: 0.65f);
    }

    private static void AddDoveCoo(float[] l, float[] r, float startSec, float pan, float pitch, float gain)
    {
        // 3 gentle syllables: short coo (0.28s), long warm rising-falling coo (0.58s), soft tail coo (0.26s)
        (float Off, float Dur, float F0, float F1)[] notes =
        [
            (0.00f, 0.26f, 470f, 515f),
            (0.36f, 0.58f, 520f, 465f),
            (1.04f, 0.26f, 460f, 430f),
        ];
        float lg = MathF.Cos(pan * MathF.PI * 0.5f) * gain;
        float rg = MathF.Sin(pan * MathF.PI * 0.5f) * gain;
        foreach (var nt in notes)
        {
            int i0 = (int)((startSec + nt.Off) * SampleRate);
            int len = (int)(nt.Dur * SampleRate);
            float ph = 0f;
            for (int k = 0; k < len; k++)
            {
                int idx = i0 + k;
                if ((uint)idx >= (uint)l.Length) break;
                float u = k / (float)len;
                float env = MathF.Sin(u * MathF.PI) * MathF.Pow(MathF.Sin(u * MathF.PI), 0.35f);
                float f = (nt.F0 + (nt.F1 - nt.F0) * u) * pitch * (1f + 0.012f * MathF.Sin(u * 26f));
                ph += MathF.Tau * f / SampleRate;
                float s = (MathF.Sin(ph) * 0.85f + MathF.Sin(ph * 2f) * 0.12f) * env;
                l[idx] += s * lg;
                r[idx] += s * rg;
            }
        }
    }

    /// <summary>Muzdalifah serene open-sky desert night: soft velvety breeze, delicate crickets, faint resting camp.</summary>
    private static void GenNightDesert(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var lpL = Biquad.LowPass(220f, 0.7f);
        var lpR = Biquad.LowPass(220f, 0.7f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float swell = 0.65f + 0.35f * MathF.Sin(t * 0.16f * MathF.Tau);
            l[i] = lpL.Step(pL.Next()) * 0.34f * swell;
            r[i] = lpR.Step(pR.Next()) * 0.34f * swell;
        }
        // Subtle distant desert crickets (gentle, non-shrill)
        AddCricket(l, r, 4180f, 0.22f, 0.045f, rate: 1.65f, phase: 0.2f);
        AddCricket(l, r, 4410f, 0.78f, 0.038f, rate: 1.92f, phase: 1.9f);
    }

    private static void AddCricket(float[] l, float[] r, float freq, float pan, float gain, float rate, float phase)
    {
        float lg = MathF.Cos(pan * MathF.PI * 0.5f) * gain;
        float rg = MathF.Sin(pan * MathF.PI * 0.5f) * gain;
        for (int i = 0; i < l.Length; i++)
        {
            float t = i / (float)SampleRate;
            float cycle = (t * rate + phase) % 1f;
            if (cycle > 0.34f) continue;
            float pulse = MathF.Sin(cycle / 0.34f * MathF.PI);
            float trill = 0.5f + 0.5f * MathF.Sin(t * 42f * MathF.Tau);
            float v = MathF.Sin(t * freq * MathF.Tau) * pulse * trill;
            l[i] += v * lg;
            r[i] += v * rg;
        }
    }

    /// <summary>Mina Jamarat Bridge concourse: grand reverberant hall acoustics + pilgrim flow murmur.</summary>
    private static void GenJamaratHall(float[] l, float[] r, DspRng rng)
    {
        GenHaramCrowd(l, r, rng);
        int n = l.Length;
        var air = new PinkNoise(rng.NextU64());
        var bp = Biquad.BandPass(160f, 0.9f);
        for (int i = 0; i < n; i++)
        {
            float hall = bp.Step(air.Next()) * 0.26f;
            l[i] = l[i] * 0.72f + hall;
            r[i] = r[i] * 0.72f + hall * 0.95f;
        }
        ApplyMarbleReverb(l, r, wet: 0.35f, decay: 0.76f);
    }

    /// <summary>Kampung Chaos warm tropical Indonesian daytime: palm breeze + cheerful kutilang/perkutut birds.</summary>
    private static void GenKampungDay(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var lpL = Biquad.LowPass(380f, 0.7f);
        var lpR = Biquad.LowPass(380f, 0.7f);
        var lfL = Biquad.BandPass(2200f, 1.0f);
        var lfR = Biquad.BandPass(2400f, 1.0f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float br = 0.5f + 0.5f * MathF.Sin(t * 0.25f * MathF.Tau);
            float sL = pL.Next(), sR = pR.Next();
            l[i] = lpL.Step(sL) * 0.30f + lfL.Step(sL) * 0.08f * br;
            r[i] = lpR.Step(sR) * 0.30f + lfR.Step(sR) * 0.08f * (1f - br * 0.4f);
        }
        AddTropicalBird(l, r, 1.1f, 0.24f, 2450f, 3250f, 0.14f);
        AddTropicalBird(l, r, 3.8f, 0.78f, 2100f, 2850f, 0.12f);
        AddTropicalBird(l, r, 6.2f, 0.38f, 2600f, 3400f, 0.11f);
    }

    private static void AddTropicalBird(float[] l, float[] r, float startSec, float pan, float fLo, float fHi, float gain)
    {
        float lg = MathF.Cos(pan * MathF.PI * 0.5f) * gain;
        float rg = MathF.Sin(pan * MathF.PI * 0.5f) * gain;
        for (int chirp = 0; chirp < 3; chirp++)
        {
            int i0 = (int)((startSec + chirp * 0.19f) * SampleRate);
            int len = (int)(0.13f * SampleRate);
            float ph = 0f;
            for (int k = 0; k < len; k++)
            {
                int idx = i0 + k;
                if ((uint)idx >= (uint)l.Length) break;
                float u = k / (float)len;
                float env = MathF.Sin(u * MathF.PI);
                float f = chirp == 1 ? fHi - (fHi - fLo) * u : fLo + (fHi - fLo) * MathF.Sin(u * MathF.PI);
                ph += MathF.Tau * f / SampleRate;
                float s = MathF.Sin(ph) * env;
                l[idx] += s * lg;
                r[idx] += s * rg;
            }
        }
    }

    /// <summary>Malam Jumat & kampung night: tropical crickets, distant rice-paddy frogs, eerie banyan breeze.</summary>
    private static void GenKampungNight(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var windL = Biquad.BandPass(310f, 2.0f);
        var windR = Biquad.BandPass(340f, 2.0f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float swell = 0.5f + 0.5f * MathF.Sin(t * 0.19f * MathF.Tau);
            l[i] = windL.Step(pL.Next()) * 0.30f * swell;
            r[i] = windR.Step(pR.Next()) * 0.30f * (1.2f - swell * 0.4f);
        }
        AddCricket(l, r, 4320f, 0.20f, 0.085f, rate: 2.1f, phase: 0.0f);
        AddCricket(l, r, 4680f, 0.80f, 0.075f, rate: 1.7f, phase: 0.55f);
        // Distant kampung night frog ("krok... krok...")
        for (int k = 0; k < 2; k++)
        {
            int i0 = (int)((2.2f + k * 4.1f) * SampleRate);
            int len = (int)(0.24f * SampleRate);
            for (int j = 0; j < len; j++)
            {
                int idx = i0 + j;
                if ((uint)idx >= (uint)l.Length) break;
                float u = j / (float)len;
                float env = MathF.Sin(u * MathF.PI) * (0.5f + 0.5f * MathF.Sin(u * 26f * MathF.Tau));
                float s = MathF.Sin(u * 0.24f * (210f + 90f * u) * MathF.Tau) * env * 0.14f;
                l[idx] += s * 0.35f; r[idx] += s * 0.85f;
            }
        }
    }

    /// <summary>Lush natural stereo rain shower.</summary>
    private static void GenRain(float[] l, float[] r, DspRng rng)
    {
        int n = l.Length;
        var pL = new PinkNoise(rng.NextU64());
        var pR = new PinkNoise(rng.NextU64());
        var hpL = Biquad.HighPass(650f, 0.7f);
        var hpR = Biquad.HighPass(650f, 0.7f);
        var lpL = Biquad.LowPass(6800f, 0.7f);
        var lpR = Biquad.LowPass(6800f, 0.7f);
        for (int i = 0; i < n; i++)
        {
            l[i] = lpL.Step(hpL.Step(pL.Next())) * 0.55f;
            r[i] = lpR.Step(hpR.Step(pR.Next())) * 0.55f;
        }
        // Subtle soft raindrops
        for (int d = 0; d < 180; d++)
        {
            int i0 = rng.Range(0, n - 400);
            float f = rng.Range(1400f, 4200f);
            float pan = rng.Range(0f, 1f);
            float g = rng.Range(0.04f, 0.11f);
            for (int k = 0; k < 280; k++)
            {
                float u = k / 280f;
                float v = MathF.Sin(u * 0.009f * f * MathF.Tau) * MathF.Exp(-u * 8f) * g;
                l[i0 + k] += v * (1f - pan);
                r[i0 + k] += v * pan;
            }
        }
    }

    // =====================================================================
    // SPATIAL WORLD EMITTER LOOPS (MONO)
    // =====================================================================

    /// <summary>Mina/Arafah high-pressure misting fan: cool turbine air hum + crisp water spray hiss.</summary>
    private static void GenMistingFan(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var mist = Biquad.BandPass(4600f, 0.75f);
        var whoosh = Biquad.BandPass(620f, 1.1f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float n = pink.Next();
            float motor = (MathF.Sin(t * 116f * MathF.Tau) * 0.12f + MathF.Sin(t * 232f * MathF.Tau) * 0.05f);
            float sweep = 0.78f + 0.22f * MathF.Sin(t * 0.45f * MathF.Tau);
            b[i] = motor + whoosh.Step(n) * 0.34f + mist.Step(n) * 0.42f * sweep;
        }
    }

    /// <summary>Hajj coach bus idling diesel engine & subtle AC compressor hum.</summary>
    private static void GenBusIdle(float[] b, DspRng rng)
    {
        var lp = Biquad.LowPass(170f, 0.8f);
        var ac = Biquad.BandPass(310f, 2.2f);
        var pink = new PinkNoise(rng.NextU64());
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float throb = 0.82f + 0.18f * MathF.Sin(t * 13.5f * MathF.Tau);
            float eng = (MathF.Sin(t * 46f * MathF.Tau) * 0.55f + MathF.Sin(t * 92f * MathF.Tau) * 0.32f + MathF.Sin(t * 138f * MathF.Tau) * 0.15f) * throb;
            float n = pink.Next();
            b[i] = lp.Step(eng + n * 0.25f) * 0.70f + ac.Step(n) * 0.14f;
        }
    }

    /// <summary>Miqat ablution pavilion: flowing tiled water stream + natural Minnaert bubble droplets.</summary>
    private static void GenWaterFlow(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var stream = Biquad.BandPass(1650f, 0.85f);
        for (int i = 0; i < b.Length; i++)
            b[i] = stream.Step(pink.Next()) * 0.45f;
        AddWaterBubbles(b, rng, count: 220, fMin: 680f, fMax: 2400f, gain: 0.28f);
    }

    /// <summary>Zamzam cooler station: gentle chilled hum + light crystalline water trickle.</summary>
    private static void GenZamzamCooler(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var trickle = Biquad.BandPass(2400f, 1.4f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float hum = MathF.Sin(t * 100f * MathF.Tau) * 0.14f + MathF.Sin(t * 200f * MathF.Tau) * 0.05f;
            b[i] = hum + trickle.Step(pink.Next()) * 0.22f;
        }
        AddWaterBubbles(b, rng, count: 80, fMin: 1100f, fMax: 3000f, gain: 0.18f);
    }

    /// <summary>Arafah/Mina Maktab tent: soft canvas breeze flutter + gentle desert AC hum.</summary>
    private static void GenTentFlutter(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var canvas = Biquad.BandPass(220f, 1.5f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float flap = 0.45f + 0.55f * MathF.Pow(0.5f + 0.5f * MathF.Sin(t * 1.4f * MathF.Tau + MathF.Sin(t * 0.5f * MathF.Tau) * 2f), 2f);
            float ac = MathF.Sin(t * 120f * MathF.Tau) * 0.10f;
            b[i] = canvas.Step(pink.Next()) * 0.55f * flap + ac;
        }
    }

    /// <summary>Warm crackling bamboo torch fire (Malam Jumat).</summary>
    private static void GenTorchFire(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var flame = Biquad.LowPass(420f, 0.8f);
        for (int i = 0; i < b.Length; i++)
            b[i] = flame.Step(pink.Next()) * 0.42f;
        for (int c = 0; c < 110; c++)
        {
            int i0 = rng.Range(0, b.Length - 220);
            float g = rng.Range(0.18f, 0.55f);
            var hp = Biquad.BandPass(rng.Range(2400f, 6200f), 2.5f);
            for (int k = 0; k < 160; k++)
                b[i0 + k] += hp.Step(rng.White()) * MathF.Exp(-k / 24f) * g;
        }
    }

    /// <summary>Soft kampung fish pond & rice paddy water ripple.</summary>
    private static void GenPondWater(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var lp = Biquad.BandPass(880f, 1.1f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            b[i] = lp.Step(pink.Next()) * 0.25f * (0.7f + 0.3f * MathF.Sin(t * 0.6f * MathF.Tau));
        }
        AddWaterBubbles(b, rng, count: 65, fMin: 500f, fMax: 1500f, gain: 0.22f);
    }

    // =====================================================================
    // SURFACE-AWARE FOOTSTEPS
    // =====================================================================

    private static void GenStepMarble(float[] b, DspRng rng)
    {
        // Crisp light sandal tap on polished marble + faint courtyard slapback
        var bp = Biquad.BandPass(1650f, 1.6f);
        var lp = Biquad.LowPass(340f, 0.9f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float tap = MathF.Exp(-t * 95f) * bp.Step(rng.White()) * 0.9f;
            float heel = MathF.Exp(-t * 62f) * MathF.Sin(t * 175f * MathF.Tau) * 0.45f;
            float echo = t > 0.065f ? MathF.Exp(-(t - 0.065f) * 45f) * lp.Step(rng.White()) * 0.14f : 0f;
            b[i] = tap + heel + echo;
        }
    }

    private static void GenStepSand(float[] b, DspRng rng)
    {
        // Crunchy dry Arabian sand & fine gravel underfoot
        var bp = Biquad.BandPass(2450f, 0.8f);
        var gr = Biquad.BandPass(4800f, 1.5f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = MathF.Sin(MathF.Min(1f, t / 0.18f) * MathF.PI) * MathF.Exp(-t * 9f);
            float w = rng.White();
            float grit = rng.NextFloat() > 0.965f ? rng.White() * 0.9f : 0f;
            b[i] = (bp.Step(w) * 0.65f + gr.Step(w + grit) * 0.48f) * env;
        }
    }

    private static void GenStepRoad(float[] b, DspRng rng)
    {
        var bp = Biquad.BandPass(980f, 1.2f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            b[i] = (bp.Step(rng.White()) * 0.65f + MathF.Sin(t * 130f * MathF.Tau) * 0.55f) * MathF.Exp(-t * 58f);
        }
    }

    private static void GenStepGrass(float[] b, DspRng rng)
    {
        var bp = Biquad.BandPass(1900f, 0.7f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = MathF.Sin(MathF.Min(1f, t / 0.17f) * MathF.PI) * MathF.Exp(-t * 11f);
            b[i] = bp.Step(rng.White()) * env * 0.85f + MathF.Sin(t * 95f * MathF.Tau) * MathF.Exp(-t * 48f) * 0.30f;
        }
    }

    // =====================================================================
    // MANASIK HAJI & UMRAH RITE SOUNDS (Respectful, Reverberant, Organic)
    // =====================================================================

    /// <summary>
    /// Respectful, solemn Makkah/Madinah Hijaz-maqam harmonic resonance call (breathy acoustic ney
    /// & velvety reverberant choir-formant pad in D Hijaz: D4-Eb4-F#4-G4-A4-Bb4) echoing across marble.
    /// Players can also drop a recorded assets/audio/manasik_adzan.wav to override it directly.
    /// </summary>
    private static void GenManasikAdzan(float[] l, float[] r, DspRng rng)
    {
        // D Hijaz scale frequencies (Hz): D4=293.66, Eb4=311.13, F#4=369.99, G4=392.00, A4=440.00, Bb4=466.16
        (float Start, float Dur, float F0, float F1, float Gain)[] phrase =
        [
            (0.15f, 1.45f, 293.66f, 369.99f, 0.55f), // solemn rising call D4 -> F#4
            (1.55f, 1.50f, 440.00f, 466.16f, 0.72f), // soaring peak A4 -> Bb4
            (2.98f, 1.35f, 440.00f, 392.00f, 0.64f), // warm descent A4 -> G4
            (4.25f, 1.95f, 369.99f, 293.66f, 0.62f), // resolving Hijaz cadence F#4 -> Eb4 -> D4
        ];
        // Subtle warm drone fifth (D3 + A3) underneath
        for (int i = 0; i < l.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = MathF.Sin(MathF.Min(1f, t / 6.8f) * MathF.PI) * 0.14f;
            float drone = MathF.Sin(t * 146.83f * MathF.Tau) * 0.65f + MathF.Sin(t * 220.0f * MathF.Tau) * 0.35f;
            l[i] += drone * env;
            r[i] += drone * env;
        }
        var breath = new PinkNoise(rng.NextU64());
        var breathBp = Biquad.BandPass(1250f, 2.6f);
        foreach (var nt in phrase)
        {
            int i0 = (int)(nt.Start * SampleRate);
            int len = (int)(nt.Dur * SampleRate);
            float ph = 0f;
            for (int k = 0; k < len; k++)
            {
                int idx = i0 + k;
                if ((uint)idx >= (uint)l.Length) break;
                float u = k / (float)len;
                float env = SmoothAttackRelease(u, 0.18f, 0.32f) * nt.Gain;
                // Smooth Hijaz glide + gentle expressive vibrato
                float glide = SmoothStep(0.15f, 0.75f, u);
                float f = (nt.F0 + (nt.F1 - nt.F0) * glide) * (1f + 0.009f * MathF.Sin(u * 28f) * SmoothStep(0.2f, 0.5f, u));
                ph += MathF.Tau * f / SampleRate;
                // Warm acoustic ney + soft choral formant harmonics
                float tone = MathF.Sin(ph) * 0.62f + MathF.Sin(ph * 2f) * 0.24f + MathF.Sin(ph * 3f) * 0.09f + MathF.Sin(ph * 4f) * 0.03f;
                float air = breathBp.Step(breath.Next()) * 0.16f;
                float v = (tone + air) * env;
                l[idx] += v * 0.96f;
                r[idx] += v * 1.00f;
            }
        }
        ApplyMarbleReverb(l, r, wet: 0.58f, decay: 0.85f);
    }

    /// <summary>Peaceful Hijaz/Bayati acoustic oud & soft reverberant pad for Talbiyah / Niat.</summary>
    private static void GenManasikTalbiyah(float[] l, float[] r, DspRng rng)
    {
        // Warm acoustic plucked oud arpeggio: D3, A3, D4, F#4, A4
        (float T, float F, float Pan)[] notes =
        [
            (0.05f, 146.83f, 0.35f),
            (0.28f, 220.00f, 0.62f),
            (0.52f, 293.66f, 0.44f),
            (0.80f, 369.99f, 0.58f),
            (1.12f, 440.00f, 0.50f),
        ];
        foreach (var nt in notes) AddOudPluck(l, r, nt.T, nt.F, nt.Pan, 0.42f, rng);
        AddWarmPadChord(l, r, 0.35f, 3.3f, [293.66f, 369.99f, 440.00f], 0.24f);
        ApplyMarbleReverb(l, r, wet: 0.50f, decay: 0.82f);
    }

    /// <summary>Gentle serene 2-note marble chime when completing a Tawaf lap or Sa'i trip.</summary>
    private static void GenManasikLap(float[] l, float[] r, DspRng rng)
    {
        AddOudPluck(l, r, 0.02f, 392.00f, 0.42f, 0.45f, rng);
        AddOudPluck(l, r, 0.24f, 587.33f, 0.58f, 0.48f, rng);
        ApplyMarbleReverb(l, r, wet: 0.44f, decay: 0.78f);
    }

    /// <summary>Tranquil meditative harmonic swell when raising hands in Dua / Wukuf / Safa-Marwah.</summary>
    private static void GenManasikDoa(float[] l, float[] r, DspRng rng)
    {
        AddWarmPadChord(l, r, 0.08f, 2.8f, [293.66f, 440.00f, 587.33f], 0.34f);
        AddOudPluck(l, r, 0.10f, 293.66f, 0.46f, 0.32f, rng);
        AddOudPluck(l, r, 0.55f, 440.00f, 0.56f, 0.28f, rng);
        ApplyMarbleReverb(l, r, wet: 0.54f, decay: 0.83f);
    }

    /// <summary>Warm resolving Hijaz cadence when completing a full ritual stage (7 laps / 7 trips / Tahallul).</summary>
    private static void GenManasikComplete(float[] l, float[] r, DspRng rng)
    {
        (float T, float F, float P)[] notes =
        [
            (0.04f, 293.66f, 0.35f),
            (0.24f, 369.99f, 0.48f),
            (0.46f, 440.00f, 0.62f),
            (0.72f, 587.33f, 0.50f),
        ];
        foreach (var nt in notes) AddOudPluck(l, r, nt.T, nt.F, nt.P, 0.46f, rng);
        AddWarmPadChord(l, r, 0.40f, 3.1f, [293.66f, 369.99f, 440.00f, 587.33f], 0.28f);
        ApplyMarbleReverb(l, r, wet: 0.52f, decay: 0.84f);
    }

    /// <summary>Refreshing ablution/bath water splash at Miqat.</summary>
    private static void GenManasikWudhu(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var bp = Biquad.BandPass(1800f, 0.75f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothAttackRelease(t / 2.4f, 0.12f, 0.25f) * (0.7f + 0.3f * MathF.Sin(t * 2.8f * MathF.Tau));
            b[i] = bp.Step(pink.Next()) * env * 0.55f;
        }
        AddWaterBubbles(b, rng, count: 160, fMin: 600f, fMax: 2400f, gain: 0.42f);
    }

    /// <summary>Crystalline Zamzam water pouring into a cup & refreshing sip.</summary>
    private static void GenManasikZamzam(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var bp = Biquad.BandPass(2200f, 1.2f);
        int pourLen = (int)(1.25f * SampleRate);
        for (int i = 0; i < pourLen; i++)
        {
            float u = i / (float)pourLen;
            float env = SmoothAttackRelease(u, 0.1f, 0.2f);
            // Rising cup-fill pitch resonance
            float cupF = 520f + 560f * u;
            b[i] = (bp.Step(pink.Next()) * 0.48f + MathF.Sin(i * MathF.Tau * cupF / SampleRate) * 0.08f) * env;
        }
        AddWaterBubbles(b, rng, count: 110, fMin: 950f, fMax: 2900f, gain: 0.45f, maxSample: pourLen);
        // Gentle refreshing swallow / sigh tail
        int s0 = (int)(1.30f * SampleRate);
        for (int k = 0; k < (int)(0.45f * SampleRate) && s0 + k < b.Length; k++)
        {
            float u = k / (0.45f * SampleRate);
            b[s0 + k] += MathF.Sin(u * 0.45f * (160f - 50f * u) * MathF.Tau) * MathF.Sin(u * MathF.PI) * 0.18f;
        }
    }

    /// <summary>Crisp dry Muzdalifah pebbles clinking together into the pouch.</summary>
    private static void GenManasikPebblePick(float[] b, DspRng rng)
    {
        float[] hits = [0.02f, 0.09f, 0.15f, 0.24f, 0.34f, 0.43f];
        foreach (float t0 in hits) AddStoneClick(b, t0, rng.Range(2400f, 5200f), rng.Range(0.45f, 0.85f), rng);
    }

    /// <summary>Quick Ihram sleeve whoosh when throwing a pebble at Jamrah.</summary>
    private static void GenManasikThrow(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        for (int i = 0; i < b.Length; i++)
        {
            float u = i / (float)b.Length;
            float env = MathF.Sin(u * MathF.PI) * MathF.Pow(1f - u, 0.4f);
            float f = 450f + 1350f * MathF.Sin(u * MathF.PI);
            // Simple resonant sweep approximation via modulated noise + soft air
            float v = pink.Next() * env;
            b[i] = v * (0.45f + 0.55f * MathF.Sin(u * f * 0.02f));
        }
        var bp = Biquad.BandPass(920f, 0.9f);
        for (int i = 0; i < b.Length; i++) b[i] = bp.Step(b[i]);
    }

    /// <summary>Realistic stone hitting travertine Jamrah wall and bouncing into the marble Hawd basin.</summary>
    private static void GenManasikPebbleHit(float[] b, DspRng rng)
    {
        AddStoneClick(b, 0.010f, 2150f, 0.95f, rng); // initial strike on travertine wall
        AddStoneClick(b, 0.075f, 3200f, 0.62f, rng); // first bounce on marble rim
        AddStoneClick(b, 0.165f, 3850f, 0.40f, rng); // tumble onto other pebbles
        AddStoneClick(b, 0.240f, 4400f, 0.24f, rng);
        AddStoneClick(b, 0.310f, 4700f, 0.13f, rng);
        // Subtle Jamarat concourse hall slapback echo
        int delay = (int)(0.095f * SampleRate);
        var lp = Biquad.LowPass(2600f, 0.7f);
        for (int i = delay; i < b.Length; i++)
            b[i] += lp.Step(b[i - delay]) * 0.28f;
    }

    /// <summary>Two crisp barber scissor snips for Tahallul.</summary>
    private static void GenManasikTahallul(float[] b, DspRng rng)
    {
        float[] snips = [0.06f, 0.38f];
        foreach (float t0 in snips)
        {
            int i0 = (int)(t0 * SampleRate);
            int len = (int)(0.16f * SampleRate);
            var bp1 = Biquad.BandPass(4800f, 4.5f);
            var bp2 = Biquad.BandPass(7600f, 5.5f);
            for (int k = 0; k < len && i0 + k < b.Length; k++)
            {
                float u = k / (float)len;
                float env = u < 0.72f ? (u / 0.72f) * 0.45f : MathF.Exp(-(u - 0.72f) * 28f);
                float w = rng.White();
                b[i0 + k] += (bp1.Step(w) * 0.65f + bp2.Step(w) * 0.55f) * env;
            }
        }
    }

    /// <summary>Hajj coach bus boarding: pneumatic air-brake hiss + warm diesel departure rev.</summary>
    private static void GenManasikBus(float[] l, float[] r, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var hp = Biquad.BandPass(3400f, 0.9f);
        var lp = Biquad.LowPass(240f, 0.85f);
        float ph = 0f;
        for (int i = 0; i < l.Length; i++)
        {
            float t = i / (float)SampleRate;
            // Air brake / door pneumatic hiss (0..0.7s)
            float hiss = t < 0.75f ? hp.Step(pink.Next()) * SmoothAttackRelease(t / 0.75f, 0.08f, 0.45f) * 0.42f : 0f;
            // Warm diesel engine ramp-up (0.45..2.5s)
            float engEnv = t > 0.35f ? SmoothAttackRelease((t - 0.35f) / 2.2f, 0.22f, 0.35f) : 0f;
            float rpm = 48f + 46f * MathF.Min(1f, MathF.Max(0f, (t - 0.45f) / 1.5f));
            ph += MathF.Tau * rpm / SampleRate;
            float eng = lp.Step((MathF.Sin(ph) * 0.6f + MathF.Sin(ph * 2f) * 0.35f + MathF.Sin(ph * 3f) * 0.2f + pink.Next() * 0.18f)) * engEnv * 0.68f;
            l[i] = hiss * 0.85f + eng;
            r[i] = hiss * 1.00f + eng * 0.96f;
        }
    }

    /// <summary>Gentle muffled double-thump heartbeat when overheated or dehydrated.</summary>
    private static void GenHeatWarn(float[] b, DspRng rng)
    {
        float[] beats = [0.06f, 0.34f];
        foreach (float t0 in beats)
        {
            int i0 = (int)(t0 * SampleRate);
            int len = (int)(0.22f * SampleRate);
            for (int k = 0; k < len && i0 + k < b.Length; k++)
            {
                float u = k / (float)len;
                float f = 68f - 28f * u;
                b[i0 + k] += MathF.Sin(u * 0.22f * f * MathF.Tau) * MathF.Sin(u * MathF.PI) * MathF.Exp(-u * 4.5f) * 0.85f;
            }
        }
    }

    // =====================================================================
    // KAMPUNG CHAOS, MALAM JUMAT & UI SFX
    // =====================================================================

    private static void GenPickup(float[] b, DspRng rng)
    {
        // Warm wooden marimba pop
        (float T, float F)[] notes = [(0.00f, 523.25f), (0.07f, 659.25f)];
        foreach (var (t0, f) in notes)
        {
            int i0 = (int)(t0 * SampleRate);
            for (int k = 0; k < b.Length - i0; k++)
            {
                float t = k / (float)SampleRate;
                b[i0 + k] += (MathF.Sin(t * f * MathF.Tau) * 0.75f + MathF.Sin(t * f * 4f * MathF.Tau) * 0.15f * MathF.Exp(-t * 28f)) * MathF.Exp(-t * 14f);
            }
        }
    }

    private static void GenQuestComplete(float[] l, float[] r, DspRng rng)
    {
        // Celebratory Indonesian pelog/pentatonic angklung-chime arpeggio
        (float T, float F, float P)[] notes =
        [
            (0.02f, 523.25f, 0.30f),
            (0.14f, 587.33f, 0.45f),
            (0.26f, 659.25f, 0.60f),
            (0.38f, 783.99f, 0.72f),
            (0.52f, 1046.5f, 0.50f),
        ];
        foreach (var nt in notes) AddOudPluck(l, r, nt.T, nt.F, nt.P, 0.45f, rng);
        ApplyMarbleReverb(l, r, wet: 0.34f, decay: 0.72f);
    }

    private static void GenToast(float[] b, DspRng rng)
    {
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            b[i] = (MathF.Sin(t * 680f * MathF.Tau) * 0.65f + MathF.Sin(t * 1020f * MathF.Tau) * 0.25f) * MathF.Exp(-t * 16f);
        }
    }

    private static void GenUiClick(float[] b, DspRng rng)
    {
        var bp = Biquad.BandPass(1800f, 2.0f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            b[i] = (MathF.Sin(t * 920f * MathF.Tau) * 0.55f + bp.Step(rng.White()) * 0.45f) * MathF.Exp(-t * 68f);
        }
    }

    /// <summary>Classic "PRIIIT!" pea-whistle for Bang Parkir.</summary>
    private static void GenWhistle(float[] b, DspRng rng)
    {
        float ph = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothAttackRelease(t / 0.92f, 0.06f, 0.20f);
            float pea = MathF.Sin(t * 36f * MathF.Tau);
            float f = 2780f + 160f * pea;
            ph += MathF.Tau * f / SampleRate;
            b[i] = (MathF.Sin(ph) * (0.72f + 0.28f * pea) + rng.White() * 0.08f) * env;
        }
    }

    private static void GenGoal(float[] l, float[] r, DspRng rng)
    {
        var pinkL = new PinkNoise(rng.NextU64());
        var pinkR = new PinkNoise(rng.NextU64());
        var bpL = Biquad.BandPass(860f, 1.1f);
        var bpR = Biquad.BandPass(960f, 1.1f);
        for (int i = 0; i < l.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothAttackRelease(t / 2.2f, 0.14f, 0.45f);
            l[i] = bpL.Step(pinkL.Next()) * env * 0.72f;
            r[i] = bpR.Step(pinkR.Next()) * env * 0.72f;
        }
        AddOudPluck(l, r, 0.05f, 523.25f, 0.4f, 0.42f, rng);
        AddOudPluck(l, r, 0.22f, 783.99f, 0.6f, 0.48f, rng);
    }

    /// <summary>Iconic Indonesian bakso bowl spoon "Ting! Ting! Ting!" porcelain modal overtones.</summary>
    private static void GenBaksoClink(float[] b, DspRng rng)
    {
        float[] hits = [0.02f, 0.24f, 0.46f];
        foreach (float t0 in hits)
        {
            int i0 = (int)(t0 * SampleRate);
            for (int k = 0; k < b.Length - i0; k++)
            {
                float t = k / (float)SampleRate;
                float v = MathF.Sin(t * 2180f * MathF.Tau) * MathF.Exp(-t * 14f) * 0.65f
                        + MathF.Sin(t * 4840f * MathF.Tau) * MathF.Exp(-t * 26f) * 0.28f
                        + MathF.Sin(t * 6020f * MathF.Tau) * MathF.Exp(-t * 42f) * 0.12f;
                b[i0 + k] += v;
            }
        }
    }

    private static void GenFlashlight(float[] b, DspRng rng)
    {
        var hp = Biquad.BandPass(3100f, 1.8f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float c1 = MathF.Exp(-t * 160f);
            float c2 = t > 0.032f ? MathF.Exp(-(t - 0.032f) * 180f) * 0.8f : 0f;
            b[i] = (hp.Step(rng.White()) * 0.7f + MathF.Sin(t * 1400f * MathF.Tau) * 0.35f) * (c1 + c2);
        }
    }

    /// <summary>Child-safe spooky wooden creak + low eerie swell for Malam Jumat Fear Director.</summary>
    private static void GenScare(float[] l, float[] r, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var bp = Biquad.BandPass(420f, 3.5f);
        for (int i = 0; i < l.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothAttackRelease(t / 2.4f, 0.25f, 0.45f);
            float sub = MathF.Sin(t * (74f - 12f * t) * MathF.Tau) * 0.45f;
            float eerie = MathF.Sin(t * (311f + 9f * MathF.Sin(t * 4f)) * MathF.Tau) * 0.18f;
            float creak = bp.Step(pink.Next()) * (0.5f + 0.5f * MathF.Sin(t * 19f * MathF.Tau)) * 0.35f;
            l[i] = (sub + eerie + creak) * env;
            r[i] = (sub + eerie * 0.85f + creak * 1.05f) * env;
        }
        ApplyMarbleReverb(l, r, wet: 0.45f, decay: 0.80f);
    }

    private static void GenGhostStun(float[] b, DspRng rng)
    {
        float ph = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float f = 620f + 1150f * MathF.Exp(-t * 4f);
            ph += MathF.Tau * f / SampleRate;
            b[i] = (MathF.Sin(ph) * 0.55f + MathF.Sin(ph * 1.5f) * 0.25f) * MathF.Exp(-t * 4.5f);
        }
    }

    private static void GenGhostWhisper(float[] b, DspRng rng)
    {
        var pink = new PinkNoise(rng.NextU64());
        var f1 = Biquad.BandPass(740f, 5.0f);
        var f2 = Biquad.BandPass(1620f, 5.5f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothAttackRelease(t / 1.8f, 0.25f, 0.45f) * (0.7f + 0.3f * MathF.Sin(t * 5.2f * MathF.Tau));
            float n = pink.Next();
            b[i] = (f1.Step(n) * 0.65f + f2.Step(n) * 0.45f) * env;
        }
    }

    private static void GenPocongHop(float[] b, DspRng rng)
    {
        var lp = Biquad.LowPass(260f, 0.9f);
        for (int i = 0; i < b.Length; i++)
        {
            float t = i / (float)SampleRate;
            float thud = MathF.Sin(t * (105f - 48f * MathF.Min(1f, t * 4f)) * MathF.Tau) * MathF.Exp(-t * 16f);
            float cloth = lp.Step(rng.White()) * MathF.Exp(-t * 22f) * 0.45f;
            b[i] = thud * 0.72f + cloth;
        }
    }

    /// <summary>Warm organic procedural NPC speech syllable ("blabber") modulated via pitch per speaker.</summary>
    private static void GenVoiceNpc(float[] b, DspRng rng)
    {
        var f1 = Biquad.BandPass(520f, 3.8f);
        var f2 = Biquad.BandPass(1320f, 4.5f);
        float ph = 0f;
        for (int i = 0; i < b.Length; i++)
        {
            float u = i / (float)b.Length;
            float env = SmoothAttackRelease(u, 0.16f, 0.35f);
            float f = 178f * (1f + 0.08f * MathF.Sin(u * MathF.PI));
            ph += MathF.Tau * f / SampleRate;
            // Warm glottal pulse (soft sawtooth-ish harmonic stack) through vocal formants
            float glot = MathF.Sin(ph) * 0.55f + MathF.Sin(ph * 2f) * 0.30f + MathF.Sin(ph * 3f) * 0.18f + MathF.Sin(ph * 4f) * 0.10f;
            b[i] = (f1.Step(glot) * 0.75f + f2.Step(glot) * 0.42f + glot * 0.22f) * env;
        }
    }

    // =====================================================================
    // DSP PRIMITIVES & REVERB
    // =====================================================================

    private static void AddWaterBubbles(float[] b, DspRng rng, int count, float fMin, float fMax, float gain, int maxSample = -1)
    {
        int limit = maxSample > 0 ? Math.Min(maxSample, b.Length - 600) : b.Length - 600;
        if (limit <= 10) return;
        for (int c = 0; c < count; c++)
        {
            int i0 = rng.Range(0, limit);
            float f0 = rng.Range(fMin, fMax);
            int len = rng.Range(180, 520);
            float g = rng.Range(0.35f, 1.0f) * gain;
            float ph = 0f;
            for (int k = 0; k < len && i0 + k < b.Length; k++)
            {
                float u = k / (float)len;
                // Minnaert acoustic bubble: pitch glides smoothly upward as bubble rises/pops
                float f = f0 * (1f + 0.48f * u);
                ph += MathF.Tau * f / SampleRate;
                b[i0 + k] += MathF.Sin(ph) * MathF.Sin(u * MathF.PI) * MathF.Exp(-u * 4.2f) * g;
            }
        }
    }

    private static void AddStoneClick(float[] b, float startSec, float freq, float gain, DspRng rng)
    {
        int i0 = (int)(startSec * SampleRate);
        int len = Math.Min((int)(0.055f * SampleRate), b.Length - i0);
        if (len <= 0 || i0 < 0) return;
        var bp = Biquad.BandPass(freq, 4.2f);
        for (int k = 0; k < len; k++)
        {
            float t = k / (float)SampleRate;
            float env = MathF.Exp(-t * 145f);
            float modal = MathF.Sin(t * freq * MathF.Tau) * 0.42f + MathF.Sin(t * freq * 1.47f * MathF.Tau) * 0.26f;
            b[i0 + k] += (bp.Step(rng.White()) * 0.75f + modal) * env * gain;
        }
    }

    private static void AddOudPluck(float[] l, float[] r, float startSec, float freq, float pan, float gain, DspRng rng)
    {
        int i0 = (int)(startSec * SampleRate);
        if (i0 < 0 || i0 >= l.Length) return;
        // Karplus-Strong style warm acoustic wooden string pluck
        int delay = Math.Max(8, (int)MathF.Round(SampleRate / freq));
        var ring = new float[delay];
        var lpInit = Biquad.LowPass(2600f, 0.7f);
        for (int k = 0; k < delay; k++) ring[k] = lpInit.Step(rng.White());
        float lg = MathF.Cos(pan * MathF.PI * 0.5f) * gain;
        float rg = MathF.Sin(pan * MathF.PI * 0.5f) * gain;
        int idx = 0;
        float prev = 0f;
        int maxLen = Math.Min(l.Length - i0, (int)(2.4f * SampleRate));
        for (int k = 0; k < maxLen; k++)
        {
            float cur = ring[idx];
            float next = 0.5f * (cur + prev) * 0.9945f;
            prev = cur;
            ring[idx] = next;
            if (++idx >= delay) idx = 0;
            float env = MathF.Min(1f, k / 64f) * MathF.Exp(-k / (1.35f * SampleRate));
            l[i0 + k] += cur * env * lg;
            r[i0 + k] += cur * env * rg;
        }
    }

    private static void AddWarmPadChord(float[] l, float[] r, float startSec, float durSec, float[] freqs, float gain)
    {
        int i0 = (int)(startSec * SampleRate);
        int len = Math.Min((int)(durSec * SampleRate), l.Length - i0);
        if (len <= 0 || i0 < 0) return;
        float perNote = gain / MathF.Max(1f, freqs.Length);
        for (int k = 0; k < len; k++)
        {
            float u = k / (float)len;
            float t = k / (float)SampleRate;
            float env = SmoothAttackRelease(u, 0.25f, 0.45f) * perNote;
            float sl = 0f, sr = 0f;
            for (int fIdx = 0; fIdx < freqs.Length; fIdx++)
            {
                float f = freqs[fIdx];
                sl += MathF.Sin(t * (f * 0.9985f) * MathF.Tau) * 0.78f + MathF.Sin(t * f * 2f * MathF.Tau) * 0.16f;
                sr += MathF.Sin(t * (f * 1.0015f) * MathF.Tau) * 0.78f + MathF.Sin(t * f * 2f * MathF.Tau) * 0.16f;
            }
            l[i0 + k] += sl * env;
            r[i0 + k] += sr * env;
        }
    }

    /// <summary>Spacious stereo Schroeder/Freeverb marble sanctuary reverb (4 damped combs + 2 allpasses per ear).</summary>
    private static void ApplyMarbleReverb(float[] l, float[] r, float wet, float decay)
    {
        int[] combL = [1087, 1297, 1511, 1747];
        int[] combR = [1109, 1321, 1543, 1783];
        var wl = ProcessSchroeder(l, combL, decay);
        var wr = ProcessSchroeder(r, combR, decay);
        float dry = 1f - wet * 0.45f;
        for (int i = 0; i < l.Length; i++)
        {
            l[i] = l[i] * dry + (wl[i] * 0.82f + wr[i] * 0.18f) * wet;
            r[i] = r[i] * dry + (wr[i] * 0.82f + wl[i] * 0.18f) * wet;
        }
    }

    private static float[] ProcessSchroeder(float[] input, int[] combLens, float feedback)
    {
        int n = input.Length;
        var sum = new float[n];
        foreach (int d in combLens)
        {
            var buf = new float[d];
            int idx = 0;
            float damp = 0f;
            for (int i = 0; i < n; i++)
            {
                float o = buf[idx];
                damp = o * 0.70f + damp * 0.30f; // warm marble air absorption
                buf[idx] = input[i] + damp * feedback;
                if (++idx >= d) idx = 0;
                sum[i] += o * 0.28f;
            }
        }
        // Two short allpass diffusers for silky tail density
        foreach (int apd in new[] { 241, 113 })
        {
            var ap = new float[apd];
            int idx = 0;
            for (int i = 0; i < n; i++)
            {
                float delayed = ap[idx];
                float v = sum[i] + delayed * 0.5f;
                ap[idx] = v;
                if (++idx >= apd) idx = 0;
                sum[i] = delayed - v * 0.5f;
            }
        }
        return sum;
    }

    private static float SmoothAttackRelease(float u, float attack, float release)
    {
        if (u <= 0f || u >= 1f) return 0f;
        float a = u < attack ? SmoothStep(0f, attack, u) : 1f;
        float r = u > 1f - release ? SmoothStep(1f, 1f - release, u) : 1f;
        return a * r;
    }

    private static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    // ---- Lightweight DSP helpers ----

    private struct DspRng
    {
        private ulong _s;
        public DspRng(ulong seed) => _s = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        public ulong NextU64() { ulong x = _s; x ^= x << 13; x ^= x >> 7; x ^= x << 17; return _s = x; }
        public float NextFloat() => (NextU64() >> 40) * (1f / 16777216f);
        public float White() => NextFloat() * 2f - 1f;
        public float Range(float lo, float hi) => lo + (hi - lo) * NextFloat();
        public int Range(int lo, int hi) => lo + (int)(NextU64() % (ulong)Math.Max(1, hi - lo));
    }

    private struct PinkNoise
    {
        private DspRng _rng;
        private float _b0, _b1, _b2, _b3, _b4, _b5, _b6;
        public PinkNoise(ulong seed) { _rng = new DspRng(seed); _b0 = _b1 = _b2 = _b3 = _b4 = _b5 = _b6 = 0f; }
        public float Next()
        {
            float w = _rng.White();
            _b0 = 0.99886f * _b0 + w * 0.0555179f;
            _b1 = 0.99332f * _b1 + w * 0.0750759f;
            _b2 = 0.96900f * _b2 + w * 0.1538520f;
            _b3 = 0.86650f * _b3 + w * 0.3104856f;
            _b4 = 0.55000f * _b4 + w * 0.5329522f;
            _b5 = -0.7616f * _b5 - w * 0.0168980f;
            float pink = (_b0 + _b1 + _b2 + _b3 + _b4 + _b5 + _b6 + w * 0.5362f) * 0.14f;
            _b6 = w * 0.115926f;
            return pink;
        }
    }

    private struct Biquad
    {
        private readonly float _b0, _b1, _b2, _a1, _a2;
        private float _x1, _x2, _y1, _y2;

        private Biquad(float b0, float b1, float b2, float a0, float a1, float a2)
        {
            _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
            _x1 = _x2 = _y1 = _y2 = 0f;
        }

        public static Biquad LowPass(float freq, float q)
        {
            float w = MathF.Tau * Math.Clamp(freq, 20f, SampleRate * 0.45f) / SampleRate;
            float cw = MathF.Cos(w), alpha = MathF.Sin(w) / (2f * q);
            return new((1 - cw) * 0.5f, 1 - cw, (1 - cw) * 0.5f, 1 + alpha, -2 * cw, 1 - alpha);
        }

        public static Biquad HighPass(float freq, float q)
        {
            float w = MathF.Tau * Math.Clamp(freq, 20f, SampleRate * 0.45f) / SampleRate;
            float cw = MathF.Cos(w), alpha = MathF.Sin(w) / (2f * q);
            return new((1 + cw) * 0.5f, -(1 + cw), (1 + cw) * 0.5f, 1 + alpha, -2 * cw, 1 - alpha);
        }

        public static Biquad BandPass(float freq, float q)
        {
            float w = MathF.Tau * Math.Clamp(freq, 20f, SampleRate * 0.45f) / SampleRate;
            float cw = MathF.Cos(w), alpha = MathF.Sin(w) / (2f * q);
            return new(alpha, 0f, -alpha, 1 + alpha, -2 * cw, 1 - alpha);
        }

        public float Step(float x)
        {
            float y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
            _x2 = _x1; _x1 = x;
            _y2 = _y1; _y1 = y;
            return y;
        }
    }
}
