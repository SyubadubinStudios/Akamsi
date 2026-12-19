using System.Numerics;
using Akamsi.AI;
using Akamsi.Core;
using Akamsi.Engine;

namespace Akamsi.Gameplay;

/// <summary>A bilingual line of authored text.</summary>
public readonly record struct Line(string Id, string En)
{
    public override string ToString() => Loc.Current == Language.Indonesian ? Id : En;
}

/// <summary>
/// A named character (NPC, merchant, ghost). Scenes reference characters by id through the "character" property
/// of an "npc" object. All names are fictional; real brands and people are always parodied.
/// </summary>
public sealed class CharacterDef
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public Line Title { get; init; }
    public Appearance Look { get; init; }
    public Faction Faction { get; init; } = Faction.Villager;
    public AgentKind Kind { get; init; } = AgentKind.Villager;
    public Personality Personality { get; init; } = Personality.Santai;
    public string? Schedule { get; init; }
    public Line[] Lines { get; init; } = [];
    /// <summary>Short persona for optional generative dialogue (never required for play).</summary>
    public string Persona { get; init; } = "";
    public float SpeedMultiplier { get; init; } = 1f;
}

public static class Looks
{
    public static Vector3 Hex(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    public static readonly Vector3[] Skins = [Hex(0xE7B98F), Hex(0xD2A074), Hex(0xB98157), Hex(0x9C6B45), Hex(0x7D5236)];
    public static readonly Vector3[] Hairs = [Hex(0x1B1612), Hex(0x2E221A), Hex(0x3B2A1E), Hex(0x8E8B86)];
    public static readonly Vector3[] Shirts = [Hex(0xD8473A), Hex(0x2F7D5C), Hex(0xF5C542), Hex(0x2D6FB2), Hex(0xEFE8D6), Hex(0x8A4FB0), Hex(0xE0803A), Hex(0x3A9FA8)];
    public static readonly Vector3[] Pants = [Hex(0x2B3445), Hex(0x4A3B2E), Hex(0x55616E), Hex(0x1F2A3A), Hex(0x6E5A3C)];

    /// <summary>Deterministic varied villager look from a seed.</summary>
    public static Appearance Random(ulong seed, bool child = false)
    {
        var r = new FastRandom(seed);
        var hair = (HairStyle)r.Range(0, 7);
        if (hair == HairStyle.Bald && child) hair = HairStyle.Short;
        return new Appearance
        {
            Skin = r.Pick(Skins), Hair = r.Pick(Hairs), Shirt = r.Pick(Shirts), Pants = r.Pick(Pants), Accent = r.Pick(Shirts),
            HairStyle = hair, Outfit = (OutfitStyle)r.Pick(new byte[] { 0, 0, 2, 4, 5, 8 }),
            Body = child ? BodyShape.Child : (BodyShape)r.Pick(new byte[] { 0, 0, 1, 2, 4, 5 }),
            Accessory = (byte)(r.Chance(0.25f) ? r.Pick(new byte[] { 4, 5 }) : 0),
        };
    }
}

/// <summary>Registry of characters for the active game.</summary>
public sealed class CharacterCatalog
{
    private readonly Dictionary<string, CharacterDef> _defs = new(StringComparer.OrdinalIgnoreCase);
    public void Add(CharacterDef d) => _defs[d.Id] = d;
    public CharacterDef? Get(string? id) => id is not null && _defs.TryGetValue(id, out var d) ? d : null;
    public IEnumerable<CharacterDef> All => _defs.Values;
}

/// <summary>Item definitions (collectibles, quest items). Values here are never premium currency.</summary>
/// <summary>Icon is a short code drawn on the inventory tile (fonts cover Latin text, not pictographs).</summary>
public sealed record ItemDef(string Id, Line Name, string Icon = "•");

public sealed class ItemCatalog
{
    private readonly Dictionary<string, ItemDef> _items = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<ItemDef> _list = [];
    public int Add(ItemDef d) { _items[d.Id] = d; _list.Add(d); return _list.Count - 1; }
    public ItemDef? Get(string id) => _items.GetValueOrDefault(id);
    public ItemDef Get(int index) => _list[index];
    public int IndexOf(string id) => _list.FindIndex(i => i.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Player inventory (item id → count).</summary>
public sealed class Inventory
{
    public Dictionary<string, int> Items { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public void Add(string id, int n = 1) => Items[id] = Count(id) + n;
    public int Count(string id) => Items.TryGetValue(id, out int n) ? n : 0;
    public bool Has(string id, int n = 1) => Count(id) >= n;
    public bool Take(string id, int n = 1)
    {
        if (!Has(id, n)) return false;
        Items[id] = Count(id) - n;
        if (Items[id] == 0) Items.Remove(id);
        return true;
    }
}
