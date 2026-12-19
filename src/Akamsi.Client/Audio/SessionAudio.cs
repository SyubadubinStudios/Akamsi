using System.Numerics;
using Akamsi.Core;
using Akamsi.ECS;
using Akamsi.Engine;
using Akamsi.Engine.Gameplay;
using Akamsi.Engine.Scene;
using Akamsi.Gameplay;
using Transform = Akamsi.Engine.Transform;

namespace Akamsi.Client.Audio;

/// <summary>
/// Drives live 3D spatial soundscape &amp; Foley for a <see cref="GameView"/>:
/// - Listens to <see cref="SoundCue"/> events from modes and plays them with stereo panning &amp; distance rolloff.
/// - Mixes multi-layer ambient atmospheres tailored to Masjidil Haram, Miqat Bir Ali, Arafah, Muzdalifah,
///   Mina/Jamarat, Kampung Chaos, and Malam Jumat, reacting dynamically to time-of-day, rain, and location.
/// - Spatializes nearby world emitters (misting fans, Hajj buses, ablution water, Zamzam coolers, Maktab tents,
///   torches, bakso cart, ponds, ghosts).
/// - Synthesizes surface-aware footsteps (marble, desert sand, asphalt, grass) from <see cref="CharacterBody.AnimPhase"/>
///   and warm procedural NPC speech blabber when dialogues open or advance.
/// </summary>
public sealed class SessionAudio : IDisposable
{
    private readonly GameSession _session;
    private readonly CameraRig _camera;
    private readonly bool _isBackdrop;
    private bool _disposed;

    // Footstep tracking
    private int _lastStepHalf = -1;
    private float _stepCooldown;

    // Dialogue blabber tracking
    private string _lastDialogueLine = "";
    private float _toastCooldown;

    // Periodic ambient detail timers (bakso clink, distant pilgrim shimmer, ghost hops)
    private float _detailTimer = 4f;
    private float _ghostTimer = 3.5f;

    // Cached prefab indices for fast spatial emitter lookup
    private readonly int _pMisting = PrefabCatalog.IndexOf("kipas_misting");
    private readonly int _pBus = PrefabCatalog.IndexOf("bus_jamaah");
    private readonly int _pWudhu = PrefabCatalog.IndexOf("tempat_wudhu");
    private readonly int _pZamzam = PrefabCatalog.IndexOf("dispenser_zamzam");
    private readonly int _pTentArafah = PrefabCatalog.IndexOf("tenda_arafah");
    private readonly int _pTentMina = PrefabCatalog.IndexOf("tenda_mina");
    private readonly int _pObor = PrefabCatalog.IndexOf("obor");
    private readonly int _pBakso = PrefabCatalog.IndexOf("gerobak_bakso");
    private readonly int _pKolam = PrefabCatalog.IndexOf("kolam");
    private readonly int _pSawah = PrefabCatalog.IndexOf("sawah");

    public SessionAudio(GameSession session, CameraRig camera, bool isBackdrop = false)
    {
        _session = session;
        _camera = camera;
        _isBackdrop = isBackdrop;
        _session.Events.Subscribe<SoundCue>(OnCue);
        _session.Toast += OnToast;
    }

    private void OnCue(SoundCue cue)
    {
        if (_disposed || _isBackdrop || !AudioEngine.IsReady) return;
        if (cue.Position is { } pos)
        {
            var (listener, right) = ListenerFrame();
            AudioEngine.PlaySpatial(cue.Id, pos, listener, right, cue.Volume, cue.Pitch, maxDist: 55f);
        }
        else
        {
            AudioEngine.Play(cue.Id, cue.Volume, cue.Pitch);
        }
    }

    private void OnToast(string _)
    {
        if (_disposed || _isBackdrop || !AudioEngine.IsReady || _toastCooldown > 0f) return;
        _toastCooldown = 0.65f;
        AudioEngine.Play(SoundIds.Toast, 0.24f, 0.96f + _session.Rng.Range(0f, 0.08f));
    }

    public void Update(float dt, bool paused)
    {
        if (_disposed || !AudioEngine.IsReady) return;
        if (_stepCooldown > 0f) _stepCooldown -= dt;
        if (_toastCooldown > 0f) _toastCooldown -= dt;

        AudioEngine.ClearLoopTargets();
        float pauseMul = paused ? 0.28f : 1.0f;

        if (_isBackdrop)
        {
            // Cozy golden-hour kampung ambience softly playing behind the main menu
            AudioEngine.SetLoop(SoundIds.AmbKampungDay, 0.22f, 0.5f, 0.98f);
            AudioEngine.Update(dt);
            return;
        }

        var (listener, right) = ListenerFrame();
        UpdateAmbience(listener, pauseMul);
        if (!paused)
        {
            UpdateSpatialEmitters(listener, right);
            UpdateFootsteps();
            UpdateDialogueVoice();
            UpdateWorldDetails(listener, right, dt);
        }
        AudioEngine.Update(dt);
    }

    private (Vector3 Listener, Vector3 Right) ListenerFrame()
    {
        Vector3 pos = _session.World.IsAlive(_session.Player)
            ? _session.World.Get<Transform>(_session.Player).Position + new Vector3(0, 1.45f, 0)
            : _camera.Position;
        var fwd = _camera.Forward;
        var flatFwd = new Vector3(fwd.X, 0f, fwd.Z);
        if (flatFwd.LengthSquared() < 1e-4f) flatFwd = Vector3.UnitZ;
        else flatFwd = Vector3.Normalize(flatFwd);
        // Right-handed Y-up: Cross(Forward, Up) points to the viewer's right ear
        var right = Vector3.Normalize(Vector3.Cross(flatFwd, Vector3.UnitY));
        return (pos, right);
    }

    // ------------------------------------------------------------------ ambient atmosphere layers
    private void UpdateAmbience(Vector3 listener, float pauseMul)
    {
        float day = _session.Env.Daylight; // 0 = night, 1 = bright day
        float rain = _session.Env.Rain;
        string profile = _session.AmbienceProfile;
        if (string.IsNullOrEmpty(profile))
            profile = _session.Mode.Info.Id switch
            {
                "malam-jumat" => SoundIds.Profiles.MalamJumat,
                _ => SoundIds.Profiles.Kampung,
            };

        switch (profile)
        {
            case SoundIds.Profiles.Haram:
            {
                // Swell warm reverberant Tawaf pilgrim murmur closer to Ka'bah (r < 50m) and inside Mas'a gallery
                float rKaaba = MathF.Sqrt(listener.X * listener.X + listener.Z * listener.Z);
                bool inMasa = listener.X > 72f && listener.X < 165f;
                float crowdGain = inMasa ? 0.44f : 0.34f + (1f - Math.Clamp(rKaaba / 75f, 0f, 1f)) * 0.24f;
                AudioEngine.SetLoop(SoundIds.AmbHaramCrowd, crowdGain * pauseMul, 0.5f, inMasa ? 1.04f : 1.0f);
                // Gentle high-courtyard open sky air
                AudioEngine.SetLoop(SoundIds.AmbDesertWind, (0.09f + (1f - day) * 0.04f) * pauseMul, 0.5f, 0.92f);
                break;
            }
            case SoundIds.Profiles.Miqat:
            {
                AudioEngine.SetLoop(SoundIds.AmbMiqatGarden, (0.34f * MathF.Max(0.45f, day)) * pauseMul, 0.5f, 1.0f);
                AudioEngine.SetLoop(SoundIds.AmbHaramCrowd, 0.14f * pauseMul, 0.5f, 0.96f); // soft arriving pilgrims
                AudioEngine.SetLoop(SoundIds.AmbDesertWind, 0.11f * pauseMul, 0.5f, 1.02f);
                break;
            }
            case SoundIds.Profiles.Arafah:
            {
                AudioEngine.SetLoop(SoundIds.AmbDesertWind, 0.32f * pauseMul, 0.5f, 1.0f);
                AudioEngine.SetLoop(SoundIds.AmbHaramCrowd, 0.20f * pauseMul, 0.5f, 0.93f); // vast camp prayer murmur
                if (day < 0.4f) AudioEngine.SetLoop(SoundIds.AmbNightDesert, (0.4f - day) * 0.65f * pauseMul, 0.5f, 1.0f);
                break;
            }
            case SoundIds.Profiles.Muzdalifah:
            {
                AudioEngine.SetLoop(SoundIds.AmbNightDesert, 0.42f * pauseMul, 0.5f, 1.0f);
                AudioEngine.SetLoop(SoundIds.AmbDesertWind, 0.16f * pauseMul, 0.5f, 0.88f);
                AudioEngine.SetLoop(SoundIds.AmbHaramCrowd, 0.11f * pauseMul, 0.5f, 0.88f); // hushed resting pilgrims
                break;
            }
            case SoundIds.Profiles.Mina:
            {
                AudioEngine.SetLoop(SoundIds.AmbJamaratHall, 0.40f * pauseMul, 0.5f, 1.0f);
                AudioEngine.SetLoop(SoundIds.AmbDesertWind, 0.18f * pauseMul, 0.5f, 1.04f);
                break;
            }
            case SoundIds.Profiles.MalamJumat:
            {
                AudioEngine.SetLoop(SoundIds.AmbKampungNight, 0.46f * pauseMul, 0.5f, 0.96f);
                break;
            }
            default:
            {
                if (day > 0.15f) AudioEngine.SetLoop(SoundIds.AmbKampungDay, 0.34f * Math.Clamp(day * 1.2f, 0f, 1f) * pauseMul, 0.5f, 1.0f);
                if (day < 0.70f) AudioEngine.SetLoop(SoundIds.AmbKampungNight, 0.34f * Math.Clamp((0.70f - day) / 0.6f, 0f, 1f) * pauseMul, 0.5f, 1.0f);
                break;
            }
        }

        if (rain > 0.05f)
            AudioEngine.SetLoop(SoundIds.AmbRain, Math.Clamp(rain * 0.55f, 0f, 0.6f) * pauseMul, 0.5f, 1.0f);
    }

    // ------------------------------------------------------------------ 3D spatial world emitters
    private void UpdateSpatialEmitters(Vector3 listener, Vector3 right)
    {
        // Track nearest instance of each world sound source (O(N) lightweight ECS scan)
        float dMist = 24f * 24f, dBus = 34f * 34f, dWudhu = 26f * 26f, dZam = 16f * 16f, dTent = 18f * 18f, dFire = 18f * 18f, dWater = 26f * 26f;
        Vector3 pMist = default, pBus = default, pWudhu = default, pZam = default, pTent = default, pFire = default, pWater = default;
        bool hasMist = false, hasBus = false, hasWudhu = false, hasZam = false, hasTent = false, hasFire = false, hasWater = false;

        _session.World.Query<Transform, Renderable>((Entity _, ref Transform t, ref Renderable r) =>
        {
            if (r.Hidden || r.PrefabIndex < 0) return;
            int idx = r.PrefabIndex;
            float dx = t.Position.X - listener.X, dz = t.Position.Z - listener.Z;
            float d2 = dx * dx + dz * dz;
            if (idx == _pMisting && d2 < dMist) { dMist = d2; pMist = t.Position; hasMist = true; }
            else if (idx == _pBus && d2 < dBus) { dBus = d2; pBus = t.Position; hasBus = true; }
            else if (idx == _pWudhu && d2 < dWudhu) { dWudhu = d2; pWudhu = t.Position; hasWudhu = true; }
            else if (idx == _pZamzam && d2 < dZam) { dZam = d2; pZam = t.Position; hasZam = true; }
            else if ((idx == _pTentArafah || idx == _pTentMina) && d2 < dTent) { dTent = d2; pTent = t.Position; hasTent = true; }
            else if (idx == _pObor && d2 < dFire) { dFire = d2; pFire = t.Position; hasFire = true; }
            else if ((idx == _pKolam || idx == _pSawah) && d2 < dWater) { dWater = d2; pWater = t.Position; hasWater = true; }
        });

        void Mix(bool has, Vector3 src, float maxR, string id, float maxVol)
        {
            if (!has) return;
            var delta = src - listener;
            float dist = delta.Length();
            if (dist >= maxR) return;
            float k = 1f - dist / maxR;
            float vol = maxVol * k * k;
            float pan = AudioEngine.ComputePan(delta, dist, right);
            AudioEngine.SetLoop(id, vol, pan, 1f);
        }

        Mix(hasMist, pMist, 24f, SoundIds.LoopMisting, 0.42f);
        Mix(hasBus, pBus, 34f, SoundIds.LoopBusIdle, 0.34f);
        Mix(hasWudhu, pWudhu, 26f, SoundIds.LoopWaterFlow, 0.38f);
        Mix(hasZam, pZam, 16f, SoundIds.LoopZamzam, 0.28f);
        Mix(hasTent, pTent, 18f, SoundIds.LoopTentFlutter, 0.30f);
        Mix(hasFire, pFire, 18f, SoundIds.LoopFire, 0.38f);
        Mix(hasWater, pWater, 26f, SoundIds.LoopWaterPond, 0.28f);
    }

    // ------------------------------------------------------------------ surface-aware footsteps
    private void UpdateFootsteps()
    {
        if (!_session.World.IsAlive(_session.Player)) return;
        ref var body = ref _session.World.Get<CharacterBody>(_session.Player);
        if (!body.Grounded || body.AnimSpeed01 < 0.12f)
        {
            _lastStepHalf = -1;
            return;
        }
        int half = (int)MathF.Floor(body.AnimPhase / MathF.PI);
        if (half == _lastStepHalf) return;
        _lastStepHalf = half;
        if (_stepCooldown > 0f) return;
        _stepCooldown = 0.14f;

        var pos = _session.World.Get<Transform>(_session.Player).Position;
        string stepId = ClassifySurface(pos);
        float vol = Math.Clamp(0.18f + body.AnimSpeed01 * 0.24f, 0.15f, 0.45f);
        float pitch = 0.90f + _session.Rng.Range(0f, 0.20f);
        AudioEngine.Play(stepId, vol, pitch);
    }

    private string ClassifySurface(Vector3 pos)
    {
        // Sample the terrain vertex color beneath the player's feet to classify marble, sand, asphalt, or grass
        var ter = _session.Terrain;
        float half = ter.HalfExtent;
        int ix = Math.Clamp((int)MathF.Round((pos.X + half) / ter.CellSize), 0, ter.Size - 1);
        int iz = Math.Clamp((int)MathF.Round((pos.Z + half) / ter.CellSize), 0, ter.Size - 1);
        var c = ter.Colors[iz * ter.Size + ix];

        // Bright white/cream marble (Masjidil Haram, Miqat plaza)
        if (c.X > 0.85f && c.Y > 0.84f && c.Z > 0.80f) return SoundIds.StepMarble;
        // Neutral grey asphalt/plaza
        if (MathF.Abs(c.X - c.Y) < 0.05f && MathF.Abs(c.Y - c.Z) < 0.06f && c.X < 0.84f) return SoundIds.StepRoad;
        // Warm Arabian desert sand/rock (Arafah, Muzdalifah, Mina)
        if (c.X > c.Y && c.Y > c.Z && c.X > 0.52f) return SoundIds.StepSand;
        // Green lush grass / dirt (Kampung Chaos, Malam Jumat)
        return SoundIds.StepGrass;
    }

    // ------------------------------------------------------------------ procedural NPC voice blabber
    private void UpdateDialogueVoice()
    {
        if (!_session.Dialogue.Open)
        {
            _lastDialogueLine = "";
            return;
        }
        string cur = _session.Dialogue.Current;
        if (string.IsNullOrEmpty(cur) || cur == _lastDialogueLine) return;
        _lastDialogueLine = cur;

        float pitch = 1.0f;
        var spk = _session.Dialogue.Speaker;
        if (_session.World.IsAlive(spk) && _session.World.TryGet<Appearance>(spk, out var look))
        {
            if (look.IsGhost)
            {
                AudioEngine.Play(SoundIds.GhostWhisper, 0.34f, 1.0f);
                return;
            }
            if (look.HairStyle is HairStyle.Hijab or HairStyle.Long or HairStyle.Bun) pitch = 1.24f;
            else if (look.Body == BodyShape.Child) pitch = 1.38f;
            else if (look.Body is BodyShape.Elder or BodyShape.Stout) pitch = 0.84f;
            else pitch = 0.94f;
        }
        else if (_session.Dialogue.SpeakerName.Contains("Ustaz", StringComparison.OrdinalIgnoreCase))
        {
            pitch = 0.88f;
        }
        AudioEngine.Play(SoundIds.VoiceNpc, 0.36f, pitch + _session.Rng.Range(-0.04f, 0.04f));
    }

    // ------------------------------------------------------------------ organic periodic world accents
    private void UpdateWorldDetails(Vector3 listener, Vector3 right, float dt)
    {
        _detailTimer -= dt;
        if (_detailTimer <= 0f)
        {
            _detailTimer = _session.Rng.Range(9f, 17f);
            if (_session.AmbienceProfile == SoundIds.Profiles.Kampung)
            {
                // Iconic occasional "Ting! Ting! Ting!" near the bakso cart in Kampung Chaos
                Vector3 baksoPos = default;
                bool hasBakso = false;
                _session.World.Query<Transform, Renderable>((Entity _, ref Transform t, ref Renderable r) =>
                {
                    if (!hasBakso && r.PrefabIndex == _pBakso) { baksoPos = t.Position; hasBakso = true; }
                });
                if (hasBakso && Vector3.Distance(baksoPos, listener) < 38f)
                    AudioEngine.PlaySpatial(SoundIds.BaksoClink, baksoPos, listener, right, 0.52f, 0.96f + _session.Rng.Range(0f, 0.08f), 40f);
            }
        }

        if (_session.AmbienceProfile == SoundIds.Profiles.MalamJumat)
        {
            _ghostTimer -= dt;
            if (_ghostTimer <= 0f)
            {
                _ghostTimer = _session.Rng.Range(2.4f, 5.0f);
                _session.World.Query<Transform, Actor, CharacterBody>((Entity e, ref Transform t, ref Actor a, ref CharacterBody b) =>
                {
                    if (a.Faction != Faction.Ghost) return;
                    if (_session.World.TryGet<Renderable>(e, out var r) && r.Hidden) return;
                    float d = Vector3.Distance(t.Position, listener);
                    if (d > 24f) return;
                    if (b.AnimSpeed01 > 0.15f)
                        AudioEngine.PlaySpatial(SoundIds.PocongHop, t.Position, listener, right, 0.55f, 0.92f + _session.Rng.Range(0f, 0.15f), 26f);
                    else if (_session.Rng.Chance(0.45f))
                        AudioEngine.PlaySpatial(SoundIds.GhostWhisper, t.Position, listener, right, 0.35f, 0.95f + _session.Rng.Range(0f, 0.1f), 26f);
                });
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.Events.Unsubscribe<SoundCue>(OnCue);
        _session.Toast -= OnToast;
        if (!_isBackdrop) AudioEngine.StopAllLoops();
    }
}
