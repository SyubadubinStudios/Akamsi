namespace Akamsi.Core;

/// <summary>Product identity and studio credits shown in docs, the launcher and the scrolling credits screen.</summary>
public static class AkamsiInfo
{
    public const string ProductName = "Akamsi";
    public const string ProductLongName = "Akamsi — Anak Kampung Sini";
    public const string Version = "0.1.0";
    public const string Creator = "Ariana Mischa Fadhila";
    public const string Studio = "Syubadubin Studios";
    public const string GameDesigner = "Raihanna Feyza Jasmine";

    public static string Tagline => Loc.T("app.tagline");

    /// <summary>"Dibuat oleh Ariana Mischa Fadhila dari Syubadubin Studios" / "Created by … of Syubadubin Studios".</summary>
    public static string CreatedBy => Loc.Current == Language.Indonesian
        ? $"Dibuat oleh {Creator} dari {Studio}"
        : $"Created by {Creator} of {Studio}";

    /// <summary>Lines for the scrolling credits screen. Headings start with '#'.</summary>
    public static IReadOnlyList<string> CreditLines()
    {
        bool id = Loc.Current == Language.Indonesian;
        return
        [
            "#" + ProductLongName,
            Tagline,
            "",
            CreatedBy,
            "",
            id ? "#Program & Arah Kreatif" : "#Programming & Creative Direction",
            Creator,
            "",
            "#Game Designer",
            GameDesigner,
            "",
            "#" + Studio,
            id ? "Studio game independen dari Indonesia" : "An independent game studio from Indonesia",
            "",
            id ? "#Teknologi" : "#Technology",
            ".NET 10 · C#",
            "Rust (akamsi-native)",
            "raylib · Raylib-cs",
            "BepuPhysics v2",
            "LiteNetLib · ASP.NET Core · SignalR",
            "SQLite · Roslyn",
            "",
            id ? "#Terima Kasih Kepada" : "#Special Thanks",
            id ? "Warga kampung di seluruh Nusantara" : "Kampung folks all across the archipelago",
            id ? "Abang bakso yang selalu lewat jam empat sore" : "The bakso vendor who always passes at 4 PM",
            id ? "Tukang parkir yang muncul entah dari mana" : "The parking attendant who appears out of nowhere",
            id ? "Para kreator dan pemain Akamsi" : "Every Akamsi creator and player",
            "",
            id ? "#Catatan Budaya" : "#Cultural Note",
            id ? "Semua tokoh adalah parodi fiktif." : "All characters are fictional parodies.",
            id ? "Folklor diceritakan ulang dengan hormat." : "Folklore is retold with respect.",
            "",
            "© 2026 " + Creator + " · " + GameDesigner + " — " + Studio,
            "",
            "#Akamsi",
            id ? "Jelajahi Nusantara, Ciptakan Duniamu." : "Explore the Archipelago, Create Your World.",
        ];
    }
}
