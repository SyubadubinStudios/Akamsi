using Akamsi.Core;
using Akamsi.Games.Manasik;
using Akamsi.Geo;

// Usage: dotnet run --project tools/Akamsi.GeoImport [-- site-id ...]
// Writes assets/geo/{site}.geo.json. Data: © OpenStreetMap contributors (ODbL), SRTM (public domain).
// No Google content is stored: Google services are used only at runtime by the game.
var ids = args.Length > 0 ? args : ManasikSites.All.Select(s => s.Id).ToArray();
string outDir = AkamsiPaths.Asset("geo");
Directory.CreateDirectory(outDir);
int failed = 0;
foreach (var id in ids)
{
    var site = ManasikSites.All.FirstOrDefault(s => s.Id == id);
    if (site is null) { Console.Error.WriteLine($"unknown site '{id}'"); failed++; continue; }
    try
    {
        var data = await SiteBaker.BakeAsync(site, Console.WriteLine);
        string path = Path.Combine(outDir, site.Id + ".geo.json");
        data.Save(path);
        Console.WriteLine($"[{site.Id}] wrote {path} ({new FileInfo(path).Length / 1024} KB), base elevation {data.BaseElevation} m");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[{site.Id}] failed: {ex.Message}");
        failed++;
    }
}
return failed == 0 ? 0 : 1;
