using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Akamsi.Engine.Scene;

/// <summary>
/// Versioned, human-readable scene format (<c>.akscene</c> JSON) shared by Studio, the Player and the Build-with-Prompt assistant.
/// </summary>
public sealed class SceneDocument
{
    public const int CurrentFormat = 1;

    public int Format { get; set; } = CurrentFormat;
    public string Name { get; set; } = "Dunia Baru";
    public string Description { get; set; } = "";
    public string Author { get; set; } = "";
    public string Genre { get; set; } = "SocialWorld";
    public bool SupportsOffline { get; set; } = true;
    public EnvironmentSettings Environment { get; set; } = new();
    public TerrainSettings Terrain { get; set; } = new();
    public List<SceneObject> Objects { get; set; } = [];
    public List<SceneScript> Scripts { get; set; } = [];
    public List<string> StoryNotes { get; set; } = [];
    public int NextId { get; set; } = 1;

    public SceneObject Add(string prefab, Vector3 position, float yaw = 0, float scale = 1, string? name = null)
    {
        var o = new SceneObject { Id = NextId++, Prefab = prefab, Name = name ?? prefab, Position = position, Yaw = yaw, Scale = scale };
        Objects.Add(o);
        return o;
    }

    public SceneObject? Find(int id) => Objects.Find(o => o.Id == id);

    public string ToJson() => JsonSerializer.Serialize(this, SceneJsonContext.Default.SceneDocument);

    public static SceneDocument FromJson(string json)
    {
        var doc = JsonSerializer.Deserialize(json, SceneJsonContext.Default.SceneDocument) ?? new SceneDocument();
        if (doc.Format > CurrentFormat) throw new InvalidDataException($"Scene format {doc.Format} is newer than supported ({CurrentFormat}).");
        foreach (var o in doc.Objects) if (o.Id >= doc.NextId) doc.NextId = o.Id + 1;
        return doc;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, ToJson());
    }

    public static SceneDocument Load(string path) => FromJson(File.ReadAllText(path));

    public SceneDocument Clone() => FromJson(ToJson());
}

public sealed class SceneObject
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Prefab { get; set; } = "";
    [JsonConverter(typeof(Vector3JsonConverter))]
    public Vector3 Position { get; set; }
    public float Yaw { get; set; }
    public float Scale { get; set; } = 1;
    [JsonConverter(typeof(Vector3JsonConverter))]
    public Vector3 Tint { get; set; } = Vector3.One;
    public string? Script { get; set; }
    public string? Dialogue { get; set; }
    public Dictionary<string, string> Properties { get; set; } = [];
}

public sealed class SceneScript
{
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
}

public enum SkyPreset { Pagi, Siang, Sore, Malam, Mendung, Hujan }

public sealed class EnvironmentSettings
{
    public float TimeOfDay { get; set; } = 9.5f;
    public float DayLengthMinutes { get; set; } = 24f;
    public bool TimeFlows { get; set; } = true;
    public SkyPreset Sky { get; set; } = SkyPreset.Pagi;
    public float FogDensity { get; set; } = 0.008f;
    public float Rain { get; set; }
}

public sealed class TerrainSettings
{
    public int Size { get; set; } = 160;
    public float CellSize { get; set; } = 1f;
    public uint Seed { get; set; } = 17;
    public float HillHeight { get; set; } = 4f;
    public float FlatRadius { get; set; } = 48f;
    public string Theme { get; set; } = "kampung";
    public List<TerrainPaint> Paths { get; set; } = [];
    public float WaterLevel { get; set; } = -0.6f;
    /// <summary>Optional baked real-world data (assets/geo/*.geo.json): heights, ground areas, roads and buildings.</summary>
    public string? GeoSource { get; set; }
    /// <summary>Polygon ground paint (x,z pairs) added by creators or games on top of the geo data.</summary>
    public List<TerrainArea> Areas { get; set; } = [];
    /// <summary>Extra extruded shapes placed by games/creators (roofs, colonnades, walls) on top of the geo buildings.</summary>
    public List<Akamsi.Engine.Geo.GeoBuilding> Buildings { get; set; } = [];
    /// <summary>Geo buildings whose footprint centroid falls inside one of these rings are not built (replaced by hand-made ones).</summary>
    public List<float[]> ExcludeRings { get; set; } = [];
}

/// <summary>Painted strip (road/gang/river) from A to B.</summary>
public sealed class TerrainPaint
{
    [JsonConverter(typeof(Vector3JsonConverter))] public Vector3 From { get; set; }
    [JsonConverter(typeof(Vector3JsonConverter))] public Vector3 To { get; set; }
    public float Width { get; set; } = 3;
    public string Kind { get; set; } = "road"; // road, dirt, sand, water, field, marble, plaza, asphalt, rock
}

public sealed class TerrainArea
{
    public string Kind { get; set; } = "plaza"; // plaza, marble, sand, rock, grass, asphalt, water
    public float[] Ring { get; set; } = [];
    /// <summary>Flatten the ground inside to this height (null = keep).</summary>
    public float? FlattenTo { get; set; }
}

public sealed class Vector3JsonConverter : JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("Expected [x,y,z].");
        reader.Read(); float x = reader.GetSingle();
        reader.Read(); float y = reader.GetSingle();
        reader.Read(); float z = reader.GetSingle();
        reader.Read();
        return new Vector3(x, y, z);
    }

    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(MathF.Round(value.X, 3));
        writer.WriteNumberValue(MathF.Round(value.Y, 3));
        writer.WriteNumberValue(MathF.Round(value.Z, 3));
        writer.WriteEndArray();
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SceneDocument))]
public partial class SceneJsonContext : JsonSerializerContext;
