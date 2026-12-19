using Akamsi.Gameplay;
using Akamsi.Games.AngkotRacing;
using Akamsi.Games.KampungChaos;
using Akamsi.Games.KerajaanLangit;
using Akamsi.Games.LegendaNusantara;
using Akamsi.Games.MalamJumat;
using Akamsi.Games.PendekarJalanan;
using Akamsi.Games.PenjagaRimba;
using Akamsi.Games.WarungTycoon;

namespace Akamsi.Games;

/// <summary>An entry on the launcher. Every built-in title creates a mode; <see cref="Create"/> stays nullable so
/// future titles can be listed as "coming soon" before they are playable.</summary>
public sealed record GameEntry(GameInfo Info, Func<IGameMode>? Create)
{
    public bool Playable => Create is not null;
}

/// <summary>The built-in titles: the 8 from the design document plus the Manasik hajj and umrah simulation.</summary>
public static class GameCatalog
{
    public static IReadOnlyList<GameEntry> All { get; } =
    [
        Entry(() => new KampungChaosMode()),
        Entry(() => new MalamJumatMode()),
        Entry(() => new Manasik.ManasikMode()),
        Entry(() => new LegendaNusantaraMode()),
        Entry(() => new AngkotRacingMode()),
        Entry(() => new WarungTycoonMode()),
        Entry(() => new PendekarJalananMode()),
        Entry(() => new PenjagaRimbaMode()),
        Entry(() => new KerajaanLangitMode()),
    ];

    private static GameEntry Entry(Func<IGameMode> create) => new(create().Info, create);

    public static GameEntry? Find(string id) => All.FirstOrDefault(g => g.Info.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
