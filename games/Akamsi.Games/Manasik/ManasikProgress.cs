using System.Globalization;
using Akamsi.Core;
using Akamsi.Gameplay;

namespace Akamsi.Games.Manasik;

public enum ManasikScenario : byte { None, Umrah, Haji }

public enum RiteKind : byte { Ihram, Niat, Board, Tawaf, Shalat, Zamzam, Sai, Tahallul, Wukuf, Pebbles, Mabit, Lontar, Tasyrik }

/// <summary>One step of the journey: where it happens, what to do, the local time it starts, and how many counts it needs.</summary>
public sealed record RiteStep(Station Station, RiteKind Kind, Line Title, float Hour, int Target = 1);

/// <summary>Journey state carried from station to station (each station is its own scene/session).</summary>
public sealed class ManasikProgress
{
    public ManasikScenario Scenario { get; set; }
    public int Step { get; set; }
    public bool Female { get; set; }
    public bool InIhram { get; set; }
    public bool Bald { get; set; }
    public int Pebbles { get; set; }
    public bool Umbrella { get; set; }
    public int Score { get; set; }
    public int QuizAsked { get; set; }
    public int QuizCorrect { get; set; }
    public int PrayersJoined { get; set; }
    public float Hydration { get; set; } = 1;
    public float Heat { get; set; }
    public float Stamina { get; set; } = 1;
    public int Faints { get; set; }
    public List<string> Journal { get; set; } = [];

    public IReadOnlyList<RiteStep> Steps => Scenario == ManasikScenario.Haji ? Haji : Umrah;
    public RiteStep? Current => Scenario == ManasikScenario.None || Step >= Steps.Count ? null : Steps[Step];
    public bool Finished => Scenario != ManasikScenario.None && Step >= Steps.Count;
    public Station Station => Current?.Station ?? (Scenario == ManasikScenario.Haji ? Station.Haram : Station.Miqat);

    public static readonly RiteStep[] Umrah =
    [
        new(Station.Miqat, RiteKind.Ihram, new("Mandi sunnah & kenakan pakaian ihram", "Take the sunnah bath & put on ihram"), 7.5f),
        new(Station.Miqat, RiteKind.Niat, new("Niat umrah & talbiyah bersama pembimbing", "Make the umrah intention & talbiyah with your guide"), 7.5f),
        new(Station.Miqat, RiteKind.Board, new("Naik bus rombongan menuju Makkah", "Board the group bus to Makkah"), 7.5f),
        new(Station.Haram, RiteKind.Tawaf, new("Tawaf umrah: 7 putaran", "Umrah tawaf: 7 rounds"), 16.3f, 7),
        new(Station.Haram, RiteKind.Shalat, new("Shalat sunnah tawaf di belakang Maqam Ibrahim", "Pray 2 rakat behind the Station of Ibrahim"), 16.3f),
        new(Station.Haram, RiteKind.Zamzam, new("Minum air zamzam", "Drink zamzam water"), 16.3f),
        new(Station.Haram, RiteKind.Sai, new("Sa'i 7 kali antara Shafa dan Marwah", "Sa'i: 7 trips between Safa and Marwah"), 16.3f, 7),
        new(Station.Haram, RiteKind.Tahallul, new("Tahallul: cukur atau potong rambut", "Tahallul: shave or trim your hair"), 16.3f),
    ];

    public static readonly RiteStep[] Haji =
    [
        new(Station.Arafah, RiteKind.Niat, new("Niat haji (tamattu': ihram dari Makkah, 8 Dzulhijjah)", "Hajj intention (tamattu': ihram from Makkah, 8 Dhul Hijjah)"), 12.2f),
        new(Station.Arafah, RiteKind.Wukuf, new("Wukuf di Arafah hingga maghrib: doa & dzikir", "Wukuf at Arafah until sunset: doa & dhikr"), 12.2f),
        new(Station.Arafah, RiteKind.Board, new("Naik bus menuju Muzdalifah", "Board the bus to Muzdalifah"), 12.2f),
        new(Station.Muzdalifah, RiteKind.Pebbles, new("Kumpulkan kerikil (4 kantong x 7)", "Gather pebbles (4 bags x 7)"), 20.6f, 4),
        new(Station.Muzdalifah, RiteKind.Mabit, new("Shalat jamak & mabit hingga lewat tengah malam", "Combined prayer & stay past midnight"), 20.6f),
        new(Station.Muzdalifah, RiteKind.Board, new("Naik bus menuju Mina", "Board the bus to Mina"), 20.6f),
        new(Station.Mina, RiteKind.Lontar, new("Lontar Jumrah Aqabah 7 kali (10 Dzulhijjah)", "Stone Jumrah Aqabah 7 times (10 Dhul Hijjah)"), 7.2f, 7),
        new(Station.Mina, RiteKind.Tahallul, new("Tahallul awal: cukur/potong rambut", "First tahallul: shave or trim"), 7.2f),
        new(Station.Mina, RiteKind.Board, new("Naik bus ke Masjidil Haram", "Board the bus to Masjid al-Haram"), 7.2f),
        new(Station.Haram, RiteKind.Tawaf, new("Tawaf ifadah: 7 putaran", "Tawaf al-ifadah: 7 rounds"), 10.2f, 7),
        new(Station.Haram, RiteKind.Sai, new("Sa'i haji: 7 kali Shafa-Marwah", "Hajj sa'i: 7 trips Safa-Marwah"), 10.2f, 7),
        new(Station.Haram, RiteKind.Board, new("Kembali ke Mina untuk mabit & hari tasyrik", "Return to Mina for the days of tashriq"), 10.2f),
        new(Station.Mina, RiteKind.Tasyrik, new("Lontar 3 jumrah: Ula, Wustha, Aqabah (7 x 3)", "Stone the 3 jamarat: Ula, Wustha, Aqabah (7 x 3)"), 14.2f, 21),
        new(Station.Mina, RiteKind.Board, new("Nafar: naik bus ke Masjidil Haram", "Nafar: board the bus to Masjid al-Haram"), 14.2f),
        new(Station.Haram, RiteKind.Tawaf, new("Tawaf wada' (perpisahan): 7 putaran", "Farewell tawaf: 7 rounds"), 9.2f, 7),
    ];

    public ManasikProgress Clone()
    {
        var p = (ManasikProgress)MemberwiseClone();
        p.Journal = [.. Journal];
        return p;
    }

    public void Save(Dictionary<string, string> st)
    {
        var c = CultureInfo.InvariantCulture;
        st["scenario"] = ((int)Scenario).ToString(c);
        st["step"] = Step.ToString(c);
        st["female"] = Female ? "1" : "0";
        st["ihram"] = InIhram ? "1" : "0";
        st["bald"] = Bald ? "1" : "0";
        st["pebbles"] = Pebbles.ToString(c);
        st["umbrella"] = Umbrella ? "1" : "0";
        st["score"] = Score.ToString(c);
        st["quiz"] = $"{QuizCorrect}/{QuizAsked}";
        st["hydration"] = Hydration.ToString(c);
        st["heat"] = Heat.ToString(c);
    }

    public void Load(Dictionary<string, string> st)
    {
        var c = CultureInfo.InvariantCulture;
        if (st.TryGetValue("scenario", out var v) && int.TryParse(v, c, out int sc)) Scenario = (ManasikScenario)sc;
        if (st.TryGetValue("step", out v) && int.TryParse(v, c, out int step)) Step = step;
        Female = st.GetValueOrDefault("female") == "1";
        InIhram = st.GetValueOrDefault("ihram") == "1";
        Bald = st.GetValueOrDefault("bald") == "1";
        Umbrella = st.GetValueOrDefault("umbrella") == "1";
        if (st.TryGetValue("pebbles", out v) && int.TryParse(v, c, out int pb)) Pebbles = pb;
        if (st.TryGetValue("score", out v) && int.TryParse(v, c, out int s)) Score = s;
        if (st.TryGetValue("quiz", out v) && v.Split('/') is [var a, var b] && int.TryParse(a, c, out int qa) && int.TryParse(b, c, out int qb)) { QuizCorrect = qa; QuizAsked = qb; }
        if (st.TryGetValue("hydration", out v) && float.TryParse(v, c, out float h)) Hydration = h;
        if (st.TryGetValue("heat", out v) && float.TryParse(v, c, out float ht)) Heat = ht;
    }
}
