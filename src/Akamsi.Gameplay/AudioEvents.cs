using System.Numerics;

namespace Akamsi.Gameplay;

/// <summary>
/// Renderer- and backend-independent sound cue published through <see cref="GameSession.Events"/>.
/// Headless servers ignore it; the client audio engine plays it with 3D stereo panning and distance rolloff.
/// </summary>
public readonly record struct SoundCue(string Id, Vector3? Position = null, float Volume = 1f, float Pitch = 1f);

/// <summary>Canonical sound identifiers shared across modes, UI, and the offline audio engine.</summary>
public static class SoundIds
{
    // Ambient stereo loops
    public const string AmbHaramCrowd = "amb_haram_crowd";
    public const string AmbDesertWind = "amb_desert_wind";
    public const string AmbMiqatGarden = "amb_miqat_garden";
    public const string AmbNightDesert = "amb_night_desert";
    public const string AmbJamaratHall = "amb_jamarat_hall";
    public const string AmbKampungDay = "amb_kampung_day";
    public const string AmbKampungNight = "amb_kampung_night";
    public const string AmbRain = "amb_rain";

    // Spatial world emitter loops
    public const string LoopMisting = "loop_misting";
    public const string LoopBusIdle = "loop_bus_idle";
    public const string LoopWaterFlow = "loop_water_flow";
    public const string LoopZamzam = "loop_zamzam";
    public const string LoopTentFlutter = "loop_tent_flutter";
    public const string LoopFire = "loop_fire";
    public const string LoopWaterPond = "loop_water_pond";

    // Footsteps (surface-aware)
    public const string StepMarble = "step_marble";
    public const string StepSand = "step_sand";
    public const string StepRoad = "step_road";
    public const string StepGrass = "step_grass";

    // Manasik Haji & Umrah rites
    public const string ManasikAdzan = "manasik_adzan";
    public const string ManasikTalbiyah = "manasik_talbiyah";
    public const string ManasikLap = "manasik_lap";
    public const string ManasikDoa = "manasik_doa";
    public const string ManasikComplete = "manasik_complete";
    public const string ManasikWudhu = "manasik_wudhu";
    public const string ManasikZamzam = "manasik_zamzam";
    public const string ManasikPebblePick = "manasik_pebble_pick";
    public const string ManasikThrow = "manasik_throw";
    public const string ManasikPebbleHit = "manasik_pebble_hit";
    public const string ManasikTahallul = "manasik_tahallul";
    public const string ManasikBus = "manasik_bus";
    public const string ManasikHeatWarn = "manasik_heat_warn";

    // General gameplay, Kampung Chaos, Malam Jumat & UI
    public const string Pickup = "sfx_pickup";
    public const string QuestComplete = "sfx_quest";
    public const string Toast = "sfx_toast";
    public const string UiClick = "sfx_ui_click";
    public const string Whistle = "sfx_whistle";
    public const string Goal = "sfx_goal";
    public const string BaksoClink = "sfx_bakso_clink";
    public const string Flashlight = "sfx_flashlight";
    public const string Scare = "sfx_scare";
    public const string GhostStun = "sfx_ghost_stun";
    public const string GhostWhisper = "sfx_ghost_whisper";
    public const string PocongHop = "sfx_pocong_hop";
    public const string VoiceNpc = "sfx_voice_npc";

    /// <summary>Ambience profile tags set on <see cref="GameSession.AmbienceProfile"/> by modes.</summary>
    public static class Profiles
    {
        public const string Miqat = "manasik_miqat";
        public const string Haram = "manasik_haram";
        public const string Arafah = "manasik_arafah";
        public const string Muzdalifah = "manasik_muzdalifah";
        public const string Mina = "manasik_mina";
        public const string Kampung = "kampung";
        public const string MalamJumat = "malam_jumat";
    }
}
