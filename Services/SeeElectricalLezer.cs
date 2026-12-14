using System.Data.OleDb;
using System.Runtime.Versioning;

namespace EverythingApp.Services;

/// <summary>Een component uit een SEE Electrical-project (Tools ▸ See Electrical).</summary>
public record SepComponent(int Id, string Naam, string Code, string Locatie, string Functie, List<string> Types,
                           string Bladen, string Kabel)
{
    public string TypesTekst => string.Join(" · ", Types);
    /// <summary>Staat op minstens één blad dat geen kastblad (paneelbouw) is.</summary>
    public bool OpSchema { get; init; } = true;
    /// <summary>De leverancier(s) van de typen, uit de typedatabase van SEE.</summary>
    public string Leverancier { get; init; } = "";
}

/// <summary>Een regel van de stuklijst zoals SEE Electrical hem zelf telt (tabel AllTypes), opgeteld per type.</summary>
public record SepType(string Type, int Aantal, string Omschrijving, string Locaties);

/// <summary>
/// De eigen telling (wens Menno, 14-12-2026): zoveel van dit type op deze functie en locatie, apart voor wat op een
/// schema staat en wat alleen op een kastblad (paneelbouw) staat. Geteld zoals SEE zelf doet (AllTypes): per component met
/// een type; wat SEE overslaat (ObjectType 19500, de losse kabels) telt ook hier niet mee.
/// </summary>
public record SepTelling(string Type, string Waar, int Aantal, bool AlleenKast);

/// <summary>Een regel van de stuklijst van SEE per plek: zoveel van dit type op deze functie en locatie (voor de materiaallijst).</summary>
public record SepPlek(string Type, string Waar, int Aantal);

/// <summary>Wat er uit een .sep-bestand gelezen is.</summary>
public record SepOverzicht(string Bestand, string Projectnaam, string Klant, string Omschrijving,
                           List<SepComponent> Componenten, List<SepType> Stuklijst, int Bladen, int Potentialen)
{
    /// <summary>De stuklijst niet opgeteld: per type en plek (AllTypes).</summary>
    public List<SepPlek> Plekken { get; init; } = new();
    /// <summary>De eigen telling per type en plek, met het onderscheid schema / alleen kastblad.</summary>
    public List<SepTelling> Tellingen { get; init; } = new();
    /// <summary>Omschrijving per type (_Types).</summary>
    public Dictionary<string, string> Omschrijvingen { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Leverancier per type (_Types met _Supplier); alleen typen die er een hebben.</summary>
    public Dictionary<string, string> Leveranciers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public int Schemabladen { get; init; }
    public int Kastbladen { get; init; }
}

/// <summary>
/// Leest een projectbestand van SEE Electrical (.sep), proef 3-12-2026 (wens Peter). Een .sep is een Access-database
/// (Jet 4) met een vast wachtwoord van SEE Electrical; dat staat in appsettings.json (SeeElectrical:Wachtwoord), niet in
/// de code. Lezen gaat met de Access-driver van Microsoft (ACE OLEDB, 64-bit; komt mee met Office of als losse
/// "Access Database Engine"): zonder die driver geeft <see cref="LeesAsync"/> een melding. Alleen lezen (Mode=Read).
/// De opbouw van de tabellen komt uit de aantekeningen van een collega (wasbox-schema, sep-format.md):
/// Component + ComponentText (160030 functie, 160040..160048 typen, 160101 lengte, 160200 kabelsamenstelling),
/// Connection (waar een component op een blad staat), Content (bladen), DeviceLocation (=functie +locatie),
/// AllTypes (de stuklijsttelling van SEE zelf) en _Types (omschrijving per type).
/// </summary>
public class SeeElectricalLezer(IConfiguration config, ILogger<SeeElectricalLezer> log)
{
    private static readonly string[] Providers = { "Microsoft.ACE.OLEDB.16.0", "Microsoft.ACE.OLEDB.12.0" };

    /// <summary>Is het wachtwoord van SEE Electrical ingesteld?</summary>
    public bool Ingesteld => !string.IsNullOrWhiteSpace(config["SeeElectrical:Wachtwoord"]);

    /// <summary>Leest het bestand; bij een probleem een melding in gewone taal en geen overzicht.</summary>
    public Task<(SepOverzicht? Overzicht, string? Fout)> LeesAsync(string pad, string naam) => Task.Run(() =>
    {
        if (!OperatingSystem.IsWindows()) return ((SepOverzicht?)null, (string?)"Een .sep-bestand lezen kan alleen op Windows.");
        if (!Ingesteld) return (null, "Het wachtwoord van SEE Electrical is nog niet ingesteld (appsettings.json, SeeElectrical:Wachtwoord).");
        try
        {
            if (!IsJet(pad)) return (null, "Dit is geen projectbestand van SEE Electrical (geen Access-database).");
            return Lees(pad, naam);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "SEE Electrical: {Naam} lezen mislukt", naam);
            return (null, "Het bestand lezen lukte niet: " + ex.Message);
        }
    });

    private static bool IsJet(string pad)
    {
        using var f = File.OpenRead(pad);
        var kop = new byte[20];
        return f.Read(kop, 0, 20) == 20 && System.Text.Encoding.ASCII.GetString(kop, 4, 15) == "Standard Jet DB";
    }

    [SupportedOSPlatform("windows")]
    private (SepOverzicht?, string?) Lees(string pad, string naam)
    {
        OleDbConnection? cn = null;
        string? laatste = null;
        foreach (var provider in Providers)
        {
            var b = new OleDbConnectionStringBuilder { Provider = provider, DataSource = pad };
            b["Mode"] = "Read";
            b["Jet OLEDB:Database Password"] = config["SeeElectrical:Wachtwoord"];
            try { cn = new OleDbConnection(b.ConnectionString); cn.Open(); break; }
            catch (Exception ex) { laatste = ex.Message; cn?.Dispose(); cn = null; }
        }
        if (cn is null)
        {
            var driverWeg = laatste is null || laatste.Contains("not registered", StringComparison.OrdinalIgnoreCase)
                            || laatste.Contains("niet geregistreerd", StringComparison.OrdinalIgnoreCase);
            return (null, driverWeg
                ? "Op de server ontbreekt de Access-driver van Microsoft (Access Database Engine, 64-bit). Die is nodig om een .sep-bestand te lezen."
                : "Het bestand openen lukte niet: " + laatste);
        }

        using (cn)
        {
            // projectteksten
            var project = new Dictionary<int, string>();
            foreach (var r in Rijen(cn, "SELECT TextId, [Text] FROM ProjectText WHERE TextId IN (100010, 100020, 100200, 100610)"))
                project[Convert.ToInt32(r[0])] = Tekst(r[1]);

            // de eigenschappen per component
            var functie = new Dictionary<int, string>();
            var types = new Dictionary<int, SortedDictionary<int, string>>();
            var lengte = new Dictionary<int, string>();
            var samenstelling = new Dictionary<int, string>();
            foreach (var r in Rijen(cn, "SELECT ComponentCounter, TextId, [Text] FROM ComponentText " +
                                        "WHERE TextId = 160030 OR TextId = 160101 OR TextId = 160200 OR (TextId >= 160040 AND TextId <= 160048)"))
            {
                var id = Convert.ToInt32(r[0]); var soort = Convert.ToInt32(r[1]); var t = Tekst(r[2]);
                if (t.Length == 0) continue;
                if (soort == 160030) functie[id] = t;
                else if (soort == 160101) lengte[id] = t;
                else if (soort == 160200) samenstelling[id] = t;
                else
                {
                    if (!types.TryGetValue(id, out var lijst)) types[id] = lijst = new();
                    lijst[soort] = t;
                }
            }

            // op welke bladen een component staat; Page telt per tekeningsoort, dus kastbladen krijgen een K ervoor
            var bladen = new Dictionary<int, SortedSet<(int Soort, int Blad)>>();
            // ObjectType 19500 = wat SEE niet in zijn stuklijst telt (de losse kabels met een type, zoals M12-kabels)
            var nietInStuklijst = new HashSet<int>();
            foreach (var r in Rijen(cn, "SELECT DISTINCT n.CompCounter, p.DrawingType, p.Page, n.ObjectType FROM [Connection] AS n " +
                                        "INNER JOIN Content AS p ON p.Counter = n.PageCounter"))
            {
                if (r[0] is DBNull) continue;
                var id = Convert.ToInt32(r[0]);
                if (r[3] is not DBNull && Convert.ToInt32(r[3]) == 19500) nietInStuklijst.Add(id);
                if (!bladen.TryGetValue(id, out var set)) bladen[id] = set = new();
                set.Add((r[1] is DBNull ? 0 : Convert.ToInt32(r[1]), r[2] is DBNull ? 0 : Convert.ToInt32(r[2])));
            }

            // de componenten die op een blad staan (de rest zijn restanten uit het sjabloon)
            // dezelfde naam op dezelfde locatie komt meer keren voor (kastblad, begin en eind van een kabel): één regel
            var samen = new Dictionary<(string, string), (int Id, string Code, string Functie, List<string> Types, SortedSet<(int Soort, int Blad)> Bladen, string Kabel)>();
            var potentialen = 0;
            var namen = new Dictionary<(string, string), (string Naam, string Locatie)>();
            // de eigen telling voor de stuklijst: per component (Counter) met een type, zoals SEE zelf telt, maar met
            // het onderscheid of hij op een schema staat of alleen op een kastblad (DrawingType 1100)
            var telling = new Dictionary<(string Type, string Waar, bool AlleenKast), int>();
            foreach (var r in Rijen(cn, "SELECT c.Counter, c.Name, c.ComponentCode, d.FullDevLoc FROM Component AS c " +
                                        "LEFT JOIN DeviceLocation AS d ON d.Counter = c.DeviceLocationCounter"))
            {
                var id = Convert.ToInt32(r[0]);
                if (!bladen.TryGetValue(id, out var op)) continue;
                var cnaam = Tekst(r[1]); var code = Tekst(r[2]);
                if (types.TryGetValue(id, out var voorTelling) && !nietInStuklijst.Contains(id))
                {
                    var alleenKast = op.All(b => b.Soort == 1100);
                    foreach (var t in voorTelling.Values)
                    {
                        var k = (t, Tekst(r[3]), alleenKast);
                        telling[k] = telling.GetValueOrDefault(k) + 1;
                    }
                }
                // zonder code en zonder "-" vooraan: een potentiaal of signaal (L1, PE, 24VDC), geen onderdeel
                if (code.Length == 0 && !cnaam.StartsWith('-')) { potentialen++; continue; }
                var kabel = string.Join(" · ", new[]
                {
                    samenstelling.GetValueOrDefault(id, ""),
                    lengte.TryGetValue(id, out var l) ? l + " m" : ""
                }.Where(x => x.Length > 0));
                // zonder code in de database: de letter uit de naam ("-200W3" = W)
                if (code.Length == 0) code = LetterUit(cnaam);
                var sleutel = (cnaam.ToUpperInvariant(), Tekst(r[3]).ToUpperInvariant());
                var f = Regel(functie.GetValueOrDefault(id, ""));
                var tl = types.TryGetValue(id, out var lijstje) ? lijstje.Values.ToList() : new List<string>();
                if (samen.TryGetValue(sleutel, out var al))
                {
                    foreach (var t in tl) if (!al.Types.Contains(t, StringComparer.OrdinalIgnoreCase)) al.Types.Add(t);
                    al.Bladen.UnionWith(op);
                    samen[sleutel] = (al.Id, al.Code.Length > 0 ? al.Code : code, al.Functie.Length > 0 ? al.Functie : f, al.Types, al.Bladen,
                                      al.Kabel.Length > 0 ? al.Kabel : kabel);
                }
                else samen[sleutel] = (id, code, f, tl, new SortedSet<(int Soort, int Blad)>(op), kabel);
                namen[sleutel] = (namen.TryGetValue(sleutel, out var n0) ? n0 : (cnaam, Tekst(r[3])));
            }
            var componenten = samen.Select(kv => new SepComponent(kv.Value.Id, namen[kv.Key].Naam, kv.Value.Code, namen[kv.Key].Locatie,
                    kv.Value.Functie, kv.Value.Types,
                    string.Join(", ", kv.Value.Bladen.Select(b => (b.Soort == 1100 ? "K" : b.Soort == 1000 ? "" : "·") + b.Blad)), kv.Value.Kabel)
                    { OpSchema = kv.Value.Bladen.Any(b => b.Soort != 1100) })
                .OrderBy(c => c.Locatie, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Naam, new NatuurlijkeVolgorde()).ToList();

            // de stuklijst zoals SEE hem telt, opgeteld per type
            var omschrijving = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in Rijen(cn, "SELECT [Type], Description FROM _Types"))
            {
                var t = Tekst(r[0]); var o = Tekst(r[1]);
                if (t.Length > 0 && o.Length > 0) omschrijving[t] = o;
            }
            // de leverancier per type; ontbreekt de tabel of de kolom in een ouder bestand, dan zonder
            var leverancier = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var r in Rijen(cn, "SELECT t.[Type], s.Name FROM _Types AS t INNER JOIN _Supplier AS s ON s.Counter = t.Supplier"))
                {
                    var t = Tekst(r[0]); var l = Tekst(r[1]);
                    if (t.Length > 0 && l.Length > 0) leverancier[t] = l;
                }
            }
            catch (Exception ex) { log.LogInformation(ex, "SEE Electrical: leveranciers lezen lukte niet in {Naam}", naam); }
            componenten = componenten.Select(c => c with
            {
                Leverancier = string.Join(" · ", c.Types.Select(t => leverancier.GetValueOrDefault(t, "")).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            }).ToList();
            var plekken = Rijen(cn, "SELECT [Type], Device, Location, [Count] FROM AllTypes")
                .Select(r => (Type: Tekst(r[0]), Waar: (Tekst(r[1]) + " " + Tekst(r[2])).Trim(), Aantal: r[3] is DBNull ? 0 : Convert.ToInt32(r[3])))
                .Where(x => x.Type.Length > 0).ToList();
            var stuklijst = plekken
                .GroupBy(x => x.Type, StringComparer.OrdinalIgnoreCase)
                .Select(g => new SepType(g.First().Type, g.Sum(x => x.Aantal), omschrijving.GetValueOrDefault(g.Key, ""),
                    string.Join(", ", g.Where(x => x.Waar.Length > 0).GroupBy(x => x.Waar).Select(w => $"{w.Key} ({w.Sum(x => x.Aantal)})"))))
                .OrderBy(t => t.Type, StringComparer.OrdinalIgnoreCase).ToList();

            var aantalBladen = Convert.ToInt32(Rijen(cn, "SELECT COUNT(*) FROM Content").First()[0]);
            var kastbladen = Convert.ToInt32(Rijen(cn, "SELECT COUNT(*) FROM Content WHERE DrawingType = 1100").First()[0]);
            return (new SepOverzicht(naam, project.GetValueOrDefault(100010, ""), project.GetValueOrDefault(100020, ""),
                Regel(project.GetValueOrDefault(100200, "") + " " + project.GetValueOrDefault(100610, "")),
                componenten, stuklijst, aantalBladen, potentialen)
                {
                    Plekken = plekken.Select(p => new SepPlek(p.Type, p.Waar, p.Aantal)).ToList(),
                    Tellingen = telling.Select(kv => new SepTelling(kv.Key.Type, kv.Key.Waar, kv.Value, kv.Key.AlleenKast)).ToList(),
                    Omschrijvingen = omschrijving, Leveranciers = leverancier,
                    Schemabladen = aantalBladen - kastbladen, Kastbladen = kastbladen
                }, null);
        }
    }

    [SupportedOSPlatform("windows")]
    private static List<object[]> Rijen(OleDbConnection cn, string sql)
    {
        var uit = new List<object[]>();
        using var cmd = new OleDbCommand(sql, cn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var rij = new object[r.FieldCount];
            r.GetValues(rij);
            uit.Add(rij);
        }
        return uit;
    }

    /// <summary>De letter(s) van het soort component uit de naam: "-200W3" = W, "-662CB1" = CB.</summary>
    private static string LetterUit(string naam)
    {
        var m = System.Text.RegularExpressions.Regex.Match(naam, @"^-\d*([A-Za-z]{1,3})\d");
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : "";
    }

    private static string Tekst(object? o) => o is null or DBNull ? "" : (o.ToString() ?? "").Trim();

    /// <summary>Regeleinden in een tekst worden een schuine streep (functieteksten als "0.37kW / 400V").</summary>
    private static string Regel(string s)
        => string.Join(" / ", s.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>-2U10 voor -17U10: stukken met cijfers als getal vergelijken.</summary>
    private sealed class NatuurlijkeVolgorde : IComparer<string>
    {
        public int Compare(string? a, string? b)
        {
            a ??= ""; b ??= "";
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    var x = a[si..i].TrimStart('0'); var y = b[sj..j].TrimStart('0');
                    var c = x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
                    if (c != 0) return c;
                }
                else
                {
                    var c = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }
    }
}
