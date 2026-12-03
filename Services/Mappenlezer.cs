namespace EverythingApp.Services;

/// <summary>
/// Leest mappen op de server voor het bladervenster (Components/MapKiezer, Relaties ▸ Projectmap; wens Peter
/// 3-12-2026). Een browser geeft het pad van een gekozen map niet door, dus de app bladert zelf, met de rechten van
/// de service. Alleen onder de hoofdmappen uit appsettings.json (Projectmappen:Hoofdmap, meer mappen gescheiden door
/// een puntkomma): daarbuiten leest hij niets. Het bladeren leest alleen. De enige schrijfactie is
/// <see cref="MaakProjectmapAsync"/>: de standaard mapstructuur voor een nieuw project (Projecten ▸ Nieuw project),
/// een kopie van de sjabloonmap; die maakt alleen nieuwe mappen en bestanden aan en overschrijft of verwijdert nooit.
/// </summary>
public class Mappenlezer(IConfiguration config)
{
    /// <summary>De projectenschijf van MDE; geldt als de instelling ontbreekt (een lege instelling zet het uit).</summary>
    public const string StandaardHoofdmap = @"\\172.16.1.4\data\Projects";

    /// <summary>De hoofdmappen waaronder gebladerd mag worden; leeg = uitgezet.</summary>
    public IReadOnlyList<string> Hoofdmappen
        => (config["Projectmappen:Hoofdmap"] ?? StandaardHoofdmap)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(m => !m.StartsWith("VUL-IN", StringComparison.OrdinalIgnoreCase))
            .Select(Schoon).Where(m => m.Length > 0).ToList();

    /// <summary>Het pad zonder schuine streep aan het eind (een schijf als "P:\" blijft zo).</summary>
    public static string Schoon(string? pad)
    {
        var p = (pad ?? "").Trim().Replace('/', '\\');
        while (p.Length > 3 && p.EndsWith('\\')) p = p[..^1];
        return p;
    }

    /// <summary>Ligt het pad in of onder een van de hoofdmappen? Paden met ".." tellen nooit.</summary>
    public bool Binnen(string? pad)
    {
        var p = Schoon(pad);
        if (p.Length == 0 || p.Split('\\').Contains("..")) return false;
        return Hoofdmappen.Any(h => p.Equals(h, StringComparison.OrdinalIgnoreCase)
                                    || p.StartsWith(h.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>De hoofdmap waar het pad onder valt; null = erbuiten.</summary>
    public string? HoofdmapVan(string? pad)
    {
        var p = Schoon(pad);
        return Binnen(p)
            ? Hoofdmappen.Where(h => p.Equals(h, StringComparison.OrdinalIgnoreCase)
                                     || p.StartsWith(h.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(h => h.Length).First()
            : null;
    }

    /// <summary>De map met de standaard structuur (Projectmappen:Sjabloon); standaard "@New project\ProjectNr ProjectName" onder de eerste hoofdmap.</summary>
    public string Sjabloon
    {
        get
        {
            var s = Schoon(config["Projectmappen:Sjabloon"]);
            if (s.Length > 0) return s;
            return Hoofdmappen.Count > 0 ? Hoofdmappen[0].TrimEnd('\\') + @"\@New project\ProjectNr ProjectName" : "";
        }
    }

    /// <summary>De naam van een projectmap: "nummer omschrijving", zonder tekens die Windows niet toestaat.</summary>
    public static string ProjectmapNaam(int nummer, string? omschrijving)
    {
        var verboden = Path.GetInvalidFileNameChars();
        var oms = new string((omschrijving ?? "").Select(c => verboden.Contains(c) ? ' ' : c).ToArray());
        oms = string.Join(' ', oms.Split(' ', StringSplitOptions.RemoveEmptyEntries)).TrimEnd('.', ' ');
        if (oms.Length > 80) oms = oms[..80].TrimEnd('.', ' ');
        return oms.Length > 0 ? $"{nummer} {oms}" : nummer.ToString();
    }

    /// <summary>
    /// Maakt onder de klantmap de map van een nieuw project met de standaard structuur: een kopie van de sjabloonmap
    /// (alle mappen en de bestanden erin, zoals het projectdocument). Bestaat de projectmap al, dan gebeurt er niets.
    /// Er wordt nooit iets overschreven of verwijderd, en alleen onder een hoofdmap geschreven.
    /// </summary>
    public Task<(bool Gelukt, string Pad, string Melding)> MaakProjectmapAsync(string? klantmap, string naam) => Task.Run(() =>
    {
        var klant = Schoon(klantmap);
        var doel = klant.TrimEnd('\\') + "\\" + naam;
        try
        {
            if (!Binnen(klant)) return (false, doel, "De map van de klant ligt buiten de ingestelde hoofdmap.");
            if (naam.Trim().Length == 0 || naam.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !Binnen(doel))
                return (false, doel, "De naam van de projectmap is niet geldig.");
            if (!Directory.Exists(klant)) return (false, doel, "De map van de klant bestaat niet (meer): " + klant);
            var bron = Sjabloon;
            if (bron.Length == 0 || !Directory.Exists(bron)) return (false, doel, "De sjabloonmap is niet gevonden: " + bron);
            if (Directory.Exists(doel) || File.Exists(doel)) return (false, doel, "De projectmap bestaat al; er is niets gewijzigd.");

            int mappen = 1, bestanden = 0;
            Directory.CreateDirectory(doel);
            foreach (var map in Directory.EnumerateDirectories(bron, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(Path.Combine(doel, Path.GetRelativePath(bron, map)));
                mappen++;
            }
            foreach (var bestand in Directory.EnumerateFiles(bron, "*", SearchOption.AllDirectories))
            {
                var info = new FileInfo(bestand);
                if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0
                    || info.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)) continue;
                var naar = Path.Combine(doel, Path.GetRelativePath(bron, bestand));
                if (File.Exists(naar)) continue;
                File.Copy(bestand, naar, overwrite: false);
                bestanden++;
            }
            return (true, doel, $"{mappen} mappen en {bestanden} bestand{(bestanden == 1 ? "" : "en")} aangemaakt.");
        }
        catch (UnauthorizedAccessException) { return (false, doel, "De app heeft geen schrijfrechten op " + klant + "."); }
        catch (Exception ex) { return (false, doel, ex.Message); }
    });

    /// <summary>
    /// De map van een project onder de map van de klant: de map waarvan de naam met het projectnummer begint
    /// (het teken erna is geen cijfer, zodat 22302 niet 223026 vindt). Niets gevonden of niet te lezen: null.
    /// </summary>
    public Task<string?> ZoekProjectmapAsync(string? klantmap, int nummer) => Task.Run(() =>
    {
        var klant = Schoon(klantmap);
        if (klant.Length == 0 || !Binnen(klant)) return (string?)null;
        try
        {
            var nr = nummer.ToString();
            return new DirectoryInfo(klant).EnumerateDirectories(nr + "*")
                .Where(d => d.Name.Length == nr.Length || !char.IsDigit(d.Name[nr.Length]))
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .Select(d => d.FullName).FirstOrDefault();
        }
        catch { return null; }
    });

    /// <summary>Een bestand in een map (Projecten ▸ Folder).</summary>
    public record MapBestand(string Naam, long Bytes, DateTime Gewijzigd);

    /// <summary>Wat er direct in een map staat: de mappen en de bestanden, op naam.</summary>
    public record MapInhoud(List<string> Mappen, List<MapBestand> Bestanden)
    {
        public static readonly MapInhoud Leeg = new(new(), new());
    }

    /// <summary>De mappen en bestanden direct onder het pad (zonder verborgen en systeembestanden). Alleen lezen.</summary>
    public Task<(MapInhoud Inhoud, string? Fout)> InhoudAsync(string pad) => Task.Run(() =>
    {
        var p = Schoon(pad);
        if (!Binnen(p)) return (MapInhoud.Leeg, (string?)"Deze map ligt buiten de ingestelde hoofdmap.");
        try
        {
            const FileAttributes weg = FileAttributes.Hidden | FileAttributes.System;
            var map = new DirectoryInfo(p);
            var mappen = map.EnumerateDirectories().Where(d => (d.Attributes & weg) == 0)
                .Select(d => d.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var bestanden = map.EnumerateFiles()
                .Where(f => (f.Attributes & weg) == 0 && !f.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) && !f.Name.StartsWith("~$"))
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => new MapBestand(f.Name, f.Length, f.LastWriteTime)).ToList();
            return (new MapInhoud(mappen, bestanden), (string?)null);
        }
        catch (DirectoryNotFoundException) { return (MapInhoud.Leeg, "De map bestaat niet (meer)."); }
        catch (UnauthorizedAccessException) { return (MapInhoud.Leeg, "De app heeft geen rechten op deze map."); }
        catch (Exception ex) { return (MapInhoud.Leeg, ex.Message); }
    });

    /// <summary>Het pad van een bestaand bestand onder een hoofdmap, of null (voor /projectmap/bestand).</summary>
    public string? Bestand(string? pad)
    {
        var p = Schoon(pad);
        try { return Binnen(p) && File.Exists(p) ? p : null; } catch { return null; }
    }

    /// <summary>De mappen direct onder het pad, op naam. Buiten de hoofdmappen of niet te lezen: een lege lijst met de reden.</summary>
    public Task<(List<string> Mappen, string? Fout)> SubmappenAsync(string pad) => Task.Run(() =>
    {
        var p = Schoon(pad);
        if (!Binnen(p)) return (new List<string>(), (string?)"Deze map ligt buiten de ingestelde hoofdmap.");
        try
        {
            var mappen = new DirectoryInfo(p).EnumerateDirectories()
                .Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .Select(d => d.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            return (mappen, (string?)null);
        }
        catch (DirectoryNotFoundException) { return (new List<string>(), "De map bestaat niet (meer)."); }
        catch (UnauthorizedAccessException) { return (new List<string>(), "De app heeft geen rechten op deze map."); }
        catch (Exception ex) { return (new List<string>(), "De map is niet te lezen: " + ex.Message); }
    });
}
