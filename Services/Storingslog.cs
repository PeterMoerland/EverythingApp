using System.Text.RegularExpressions;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>De statussen van een storing (opzet van Stefan). Opgelost en Gesloten tellen als klaar.</summary>
public static class StoringStatus
{
    public const string Nieuw = "nieuw", Bezig = "bezig", WachtKlant = "wachtklant", WachtOnderdelen = "wachtonderdelen",
                        Opgelost = "opgelost", Gesloten = "gesloten";

    public static readonly (string Code, string Naam)[] Alle =
    {
        (Nieuw, "Nieuw"), (Bezig, "In behandeling"), (WachtKlant, "Wacht op klant"), (WachtOnderdelen, "Wacht op onderdelen"),
        (Opgelost, "Opgelost"), (Gesloten, "Gesloten"),
    };

    public static string Naam(string? code) => Alle.FirstOrDefault(s => s.Code == code).Naam ?? (code ?? "");
    public static bool IsKlaar(string? code) => code is Opgelost or Gesloten;
    public static bool Bestaat(string? code) => Alle.Any(s => s.Code == code);
}

/// <summary>
/// Een storing. Klant, machine en contactpersoon verwijzen naar de bestaande tabellen (relatie, exemplaar,
/// contactpersoon) en staan er ook als tekst bij: zo blijft een oude storing leesbaar en doorzoekbaar.
/// In lijsten zijn <see cref="Acties"/> en <see cref="Onderdelen"/> leeg.
/// </summary>
public class Storing
{
    public int Id { get; set; }
    public int? KlantId { get; set; }
    public string KlantNaam { get; set; } = "";
    /// <summary>Het exemplaar uit Producten, als de machine daaruit gekozen is.</summary>
    public int? ProductId { get; set; }
    /// <summary>De machine als tekst: het gekozen exemplaar (type en serienummer) of wat er getypt is.</summary>
    public string Machine { get; set; } = "";
    public int? ContactId { get; set; }
    public string ContactNaam { get; set; } = "";
    public string ContactTelefoon { get; set; } = "";
    public string ContactMail { get; set; } = "";
    public int? ProjectId { get; set; }
    public string ProjectTekst { get; set; } = "";
    public int? BehandelaarId { get; set; }
    public string Behandelaar { get; set; } = "";
    public string Status { get; set; } = StoringStatus.Nieuw;
    public string Titel { get; set; } = "";
    public string Probleem { get; set; } = "";
    public string Oplossing { get; set; } = "";
    public DateTime AangemeldOp { get; set; } = DateTime.Now;
    public int? AangemeldDoorId { get; set; }
    public string AangemeldDoor { get; set; } = "";
    public DateTime? AfgeslotenOp { get; set; }
    public DateTime GewijzigdOp { get; set; }
    /// <summary>In een lijst: de onderdelen kort achter elkaar ("Servomotor Omron R88M-…").</summary>
    public string OnderdelenTekst { get; set; } = "";

    public List<StoringActie> Acties { get; set; } = new();
    public List<StoringOnderdeel> Onderdelen { get; set; } = new();

    public bool Klaar => StoringStatus.IsKlaar(Status);
}

public record StoringActie(int Id, int StoringId, int? WerknemerId, string Werknemer, DateTime Moment, string Omschrijving);

/// <param name="Eerder">In hoeveel andere storingen dit typenummer voorkomt.</param>
public record StoringOnderdeel(int Id, int StoringId, int SoortId, string Soort, int? MerkId, string Merk, string Typenummer, int Eerder = 0)
{
    public string Tekst => string.Join(" ", new[] { Soort, Merk, Typenummer }.Where(x => x.Length > 0));
}

public record StoringDocument(int Id, string Naam, bool BijOplossing, DateTime? Op)
{
    public bool IsAfbeelding => ActAfbeeldingen.IsAfbeelding(Naam);
}

/// <summary>Waar op gezocht wordt; leeg = alles. Status "open" = alles wat niet opgelost of gesloten is.</summary>
public record StoringZoek(string Tekst = "", string Status = "", int? KlantId = null, int? BehandelaarId = null, int? SoortId = null,
                          int? ProductId = null, int? ProjectId = null);

/// <summary>
/// Het storingslog (Service ▸ Storingen): de app van Stefan, ingebouwd op 18-12-2026 met de bestaande relaties,
/// exemplaren, merken, werknemers en filestore in plaats van eigen stamtabellen. Tabellen: Storingen_MariaDB.sql.
/// Met <c>Storingen:Geheugen</c> staat alles in het geheugen (lokaal testen).
///
/// Wat van Stefan is overgenomen: storing + tijdlijn (acties) in plaats van één veld "oplossing", onderdelen aan de
/// storing (soort verplicht, merk en typenummer vrij), probleem en oplossing als gescheiden tekst, niets wordt gewist
/// (alleen een fout toegevoegd onderdeel of document), en de regels voor het zoeken (<see cref="Woorden"/>).
/// </summary>
public class Storingslog
{
    public const int StoreTypeProbleem = 347, StoreTypeOplossing = 348;
    public const long MaxDocument = 25_000_000;
    /// <summary>InnoDB zet woorden korter dan dit niet in de full-text index (innodb_ft_min_token_size); die gaan langs LIKE.</summary>
    private const int MinWoord = 3;

    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly FilestoreService _store;
    private bool _aanwezig;

    private readonly object _slot = new();
    private readonly List<Storing> _storingen = new();
    private readonly List<(int Id, string Naam)> _soorten = new();
    private readonly List<(int StoringId, StoringDocument D)> _documenten = new();
    private int _volgend = 1;

    public Storingslog(IConfiguration config, FilestoreService store)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Storingen:Geheugen");
        _store = store;
    }

    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");
    public bool Beschikbaar => _geheugen || Live;
    public bool Geheugen => _geheugen;
    private static string Kort(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }

    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen) return true;
        if (_aanwezig || !Live) return _aanwezig;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() " +
            "AND TABLE_NAME IN ('Storingen', 'StoringActies', 'StoringOnderdelen', 'StoringOnderdeelSoorten')", cn);
        return _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 4;
    }

    // ------------------------------------------------------------------ zoeken

    private static readonly Regex Scheiding = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

    /// <summary>
    /// De zoektekst in woorden, gesplitst zoals MariaDB indexeert: op alles wat geen letter of cijfer is. "MP-200"
    /// wordt dus "mp" en "200" (alleen het streepje weghalen geeft "mp200", en dat staat nergens in de index).
    /// </summary>
    public static List<string> Woorden(string? tekst)
        => Scheiding.Split((tekst ?? "").Trim()).Where(w => w.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();

    /// <summary>Eén schrijfwijze per soort: kleine letters, alleen letters en cijfers ("Servo-motor" = "servomotor").</summary>
    public static string Genormaliseerd(string? naam) => Scheiding.Replace((naam ?? "").ToLowerInvariant(), "");

    private static string Like(string s) => "%" + s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    private const string Kolommen =
        "s.`StoringID`, s.`RelatieID`, s.`KlantNaam`, s.`ProductID`, s.`Machine`, s.`ContactID`, s.`ContactNaam`, s.`ContactTelefoon`, " +
        "s.`ContactMail`, s.`ProjectID`, TRIM(CONCAT(COALESCE(p.`Projectnumber`, ''), ' ', COALESCE(p.`Projectdescription`, ''))), " +
        "s.`BehandelaarID`, COALESCE(wb.`NaamVoluit`, ''), s.`Status`, s.`Titel`, s.`Probleem`, COALESCE(s.`Oplossing`, ''), " +
        "s.`AangemeldOp`, s.`AangemeldDoor`, COALESCE(wa.`NaamVoluit`, ''), s.`AfgeslotenOp`, s.`GewijzigdOp`";
    private const string Van =
        " FROM `Storingen` s LEFT JOIN `Projects` p ON p.`Project-Id` = s.`ProjectID` " +
        " LEFT JOIN `Werknemers` wb ON wb.`Werknemer-id` = s.`BehandelaarID` LEFT JOIN `Werknemers` wa ON wa.`Werknemer-id` = s.`AangemeldDoor` ";

    private static Storing Lees(MySqlDataReader r)
    {
        int? Getal(int i) => r.IsDBNull(i) ? null : r.GetInt32(i);
        return new Storing
        {
            Id = r.GetInt32(0), KlantId = Getal(1), KlantNaam = r.GetString(2), ProductId = Getal(3), Machine = r.GetString(4),
            ContactId = Getal(5), ContactNaam = r.GetString(6), ContactTelefoon = r.GetString(7), ContactMail = r.GetString(8),
            ProjectId = Getal(9), ProjectTekst = r.IsDBNull(9) ? "" : r.GetString(10), BehandelaarId = Getal(11), Behandelaar = r.GetString(12),
            Status = r.GetString(13), Titel = r.GetString(14), Probleem = r.GetString(15), Oplossing = r.GetString(16),
            AangemeldOp = r.GetDateTime(17), AangemeldDoorId = Getal(18), AangemeldDoor = r.GetString(19),
            AfgeslotenOp = r.IsDBNull(20) ? null : r.GetDateTime(20), GewijzigdOp = r.GetDateTime(21),
        };
    }

    /// <summary>
    /// Zoeken. Elk woord moet ergens in de storing staan: titel, probleem, oplossing of een actie (full-text met het woord
    /// als begin, dus "storing" vindt "storingen"; een woord korter dan drie tekens zoals "E5" via LIKE), klant, machine,
    /// contactpersoon, of soort, merk of typenummer van een onderdeel; een getal mag ook het nummer van de storing zijn.
    /// De beste treffer in de tekst staat bovenaan, daarna de nieuwste. Geeft ook het totaal.
    /// </summary>
    public async Task<(List<Storing> Lijst, int Totaal)> ZoekAsync(StoringZoek z, int max = 100)
    {
        var woorden = Woorden(z.Tekst);
        max = Math.Clamp(max, 1, 500);
        if (_geheugen)
            lock (_slot)
            {
                bool In(string s, string w) => s.Contains(w, StringComparison.OrdinalIgnoreCase);
                var alle = _storingen.Where(s =>
                        (z.Status.Length == 0 || (z.Status == "open" ? !s.Klaar : s.Status == z.Status))
                        && (z.KlantId is null || s.KlantId == z.KlantId) && (z.BehandelaarId is null || s.BehandelaarId == z.BehandelaarId)
                        && (z.ProductId is null || s.ProductId == z.ProductId) && (z.ProjectId is null || s.ProjectId == z.ProjectId)
                        && (z.SoortId is null || s.Onderdelen.Any(o => o.SoortId == z.SoortId))
                        && woorden.All(w => In(s.Titel, w) || In(s.Probleem, w) || In(s.Oplossing, w) || In(s.KlantNaam, w) || In(s.Machine, w)
                                            || In(s.ContactNaam, w) || s.Id.ToString() == w || s.Acties.Any(a => In(a.Omschrijving, w))
                                            || s.Onderdelen.Any(o => In(o.Tekst, w))))
                    .OrderByDescending(s => s.AangemeldOp).ToList();
                return (alle.Take(max).Select(s => Kopie(s, false)).ToList(), alle.Count);
            }

        var lijst = new List<Storing>();
        if (!await AanwezigAsync()) return (lijst, 0);
        var waar = new List<string> { "1 = 1" };
        var vul = new List<(string Naam, object Waarde)>();
        if (z.Status == "open") waar.Add($"s.`Status` NOT IN ('{StoringStatus.Opgelost}', '{StoringStatus.Gesloten}')");
        else if (z.Status.Length > 0) { waar.Add("s.`Status` = @status"); vul.Add(("@status", z.Status)); }
        if (z.KlantId is int k) { waar.Add("s.`RelatieID` = @klant"); vul.Add(("@klant", k)); }
        if (z.BehandelaarId is int b) { waar.Add("s.`BehandelaarID` = @beh"); vul.Add(("@beh", b)); }
        if (z.ProductId is int pr) { waar.Add("s.`ProductID` = @product"); vul.Add(("@product", pr)); }
        if (z.ProjectId is int pj) { waar.Add("s.`ProjectID` = @project"); vul.Add(("@project", pj)); }
        if (z.SoortId is int so) { waar.Add("EXISTS (SELECT 1 FROM `StoringOnderdelen` o WHERE o.`StoringID` = s.`StoringID` AND o.`SoortID` = @soort)"); vul.Add(("@soort", so)); }

        const string Tekst = "MATCH(s.`Titel`, s.`Probleem`, s.`Oplossing`)";       // precies de kolommen van FT_Storingen_Tekst
        for (var i = 0; i < woorden.Count; i++)
        {
            var w = woorden[i];
            var of = new List<string>();
            if (w.Length >= MinWoord)
            {
                // "+woord*": het woord moet erin staan, als begin van een woord (de index kent geen stamvorming)
                of.Add($"{Tekst} AGAINST(@b{i} IN BOOLEAN MODE)");
                of.Add($"EXISTS (SELECT 1 FROM `StoringActies` a WHERE a.`StoringID` = s.`StoringID` AND MATCH(a.`Omschrijving`) AGAINST(@b{i} IN BOOLEAN MODE))");
                vul.Add(($"@b{i}", $"+{w}*"));
            }
            else
            {
                of.Add($"s.`Titel` LIKE @l{i} OR s.`Probleem` LIKE @l{i} OR s.`Oplossing` LIKE @l{i}");
                of.Add($"EXISTS (SELECT 1 FROM `StoringActies` a WHERE a.`StoringID` = s.`StoringID` AND a.`Omschrijving` LIKE @l{i})");
            }
            of.Add($"s.`KlantNaam` LIKE @l{i} OR s.`Machine` LIKE @l{i} OR s.`ContactNaam` LIKE @l{i}");
            of.Add("EXISTS (SELECT 1 FROM `StoringOnderdelen` o JOIN `StoringOnderdeelSoorten` os ON os.`SoortID` = o.`SoortID` " +
                   $"WHERE o.`StoringID` = s.`StoringID` AND (o.`Typenummer` LIKE @l{i} OR o.`MerkNaam` LIKE @l{i} OR os.`Naam` LIKE @l{i}))");
            if (int.TryParse(w, out var nummer)) { of.Add($"s.`StoringID` = @n{i}"); vul.Add(($"@n{i}", nummer)); }
            vul.Add(($"@l{i}", Like(w)));
            waar.Add("(" + string.Join(" OR ", of) + ")");
        }
        var lang = woorden.Where(w => w.Length >= MinWoord).ToList();
        // zonder lange woorden geen score: "ORDER BY 0" leest MariaDB als kolomnummer 0, en dat is een fout
        var volgorde = lang.Count > 0 ? $"{Tekst} AGAINST(@alle IN BOOLEAN MODE) DESC, " : "";
        if (lang.Count > 0) vul.Add(("@alle", string.Join(" ", lang.Select(w => w + "*"))));

        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        int totaal;
        await using (var tel = new MySqlCommand($"SELECT COUNT(*) FROM `Storingen` s WHERE {string.Join(" AND ", waar)}", cn))
        {
            foreach (var (n, v) in vul.Where(x => x.Naam != "@alle")) tel.Parameters.AddWithValue(n, v);
            totaal = Convert.ToInt32(await tel.ExecuteScalarAsync());
        }
        await using (var cmd = new MySqlCommand(
            $"SELECT {Kolommen}, " +
            "(SELECT GROUP_CONCAT(TRIM(CONCAT(os.`Naam`, ' ', o.`MerkNaam`, ' ', o.`Typenummer`)) ORDER BY o.`OnderdeelID` SEPARATOR '; ') " +
            "   FROM `StoringOnderdelen` o JOIN `StoringOnderdeelSoorten` os ON os.`SoortID` = o.`SoortID` WHERE o.`StoringID` = s.`StoringID`) " +
            $"{Van} WHERE {string.Join(" AND ", waar)} ORDER BY {volgorde}s.`AangemeldOp` DESC LIMIT {max}", cn))
        {
            foreach (var (n, v) in vul) cmd.Parameters.AddWithValue(n, v);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var s = Lees(r);
                s.OnderdelenTekst = r.IsDBNull(22) ? "" : Regex.Replace(r.GetString(22), @" {2,}", " ");
                lijst.Add(s);
            }
        }
        return (lijst, totaal);
    }

    private static Storing Kopie(Storing s, bool vol) => new()
    {
        Id = s.Id, KlantId = s.KlantId, KlantNaam = s.KlantNaam, ProductId = s.ProductId, Machine = s.Machine, ContactId = s.ContactId,
        ContactNaam = s.ContactNaam, ContactTelefoon = s.ContactTelefoon, ContactMail = s.ContactMail, ProjectId = s.ProjectId,
        ProjectTekst = s.ProjectTekst, BehandelaarId = s.BehandelaarId, Behandelaar = s.Behandelaar, Status = s.Status, Titel = s.Titel,
        Probleem = s.Probleem, Oplossing = s.Oplossing, AangemeldOp = s.AangemeldOp, AangemeldDoorId = s.AangemeldDoorId,
        AangemeldDoor = s.AangemeldDoor, AfgeslotenOp = s.AfgeslotenOp, GewijzigdOp = s.GewijzigdOp,
        OnderdelenTekst = string.Join("; ", s.Onderdelen.Select(o => o.Tekst)),
        Acties = vol ? s.Acties.OrderBy(a => a.Moment).ToList() : new(),
        Onderdelen = vol ? s.Onderdelen.ToList() : new(),
    };

    /// <summary>Eén storing met haar tijdlijn en onderdelen; null als ze niet bestaat.</summary>
    public async Task<Storing?> StoringAsync(int id)
    {
        if (_geheugen)
            lock (_slot)
            {
                if (_storingen.FirstOrDefault(x => x.Id == id) is not { } g) return null;
                var k = Kopie(g, true);
                k.Onderdelen = k.Onderdelen.Select(o => o with
                {
                    Eerder = o.Typenummer.Length == 0 ? 0 : _storingen.Count(x => x.Id != id && x.Onderdelen.Any(y => y.Typenummer.Equals(o.Typenummer, StringComparison.OrdinalIgnoreCase))),
                }).ToList();
                return k;
            }
        if (!await AanwezigAsync()) return null;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        Storing s;
        await using (var cmd = new MySqlCommand($"SELECT {Kolommen}{Van} WHERE s.`StoringID` = @id", cn))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            s = Lees(r);
        }
        await using (var cmd = new MySqlCommand(
            "SELECT a.`ActieID`, a.`WerknemerID`, COALESCE(w.`NaamVoluit`, ''), a.`Moment`, a.`Omschrijving` " +
            "  FROM `StoringActies` a LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = a.`WerknemerID` WHERE a.`StoringID` = @id ORDER BY a.`Moment`, a.`ActieID`", cn))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                s.Acties.Add(new StoringActie(r.GetInt32(0), id, r.IsDBNull(1) ? null : r.GetInt32(1), r.GetString(2), r.GetDateTime(3), r.GetString(4)));
        }
        await using (var cmd = new MySqlCommand(
            "SELECT o.`OnderdeelID`, o.`SoortID`, os.`Naam`, o.`MerkID`, o.`MerkNaam`, o.`Typenummer`, " +
            "       CASE WHEN o.`Typenummer` = '' THEN 0 ELSE (SELECT COUNT(DISTINCT o2.`StoringID`) FROM `StoringOnderdelen` o2 " +
            "                                                  WHERE o2.`Typenummer` = o.`Typenummer` AND o2.`StoringID` <> o.`StoringID`) END " +
            "  FROM `StoringOnderdelen` o JOIN `StoringOnderdeelSoorten` os ON os.`SoortID` = o.`SoortID` WHERE o.`StoringID` = @id ORDER BY o.`OnderdeelID`", cn))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                s.Onderdelen.Add(new StoringOnderdeel(r.GetInt32(0), id, r.GetInt32(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetInt32(3),
                                                      r.GetString(4), r.GetString(5), Convert.ToInt32(r.GetValue(6))));
        }
        return s;
    }

    // ------------------------------------------------------------------ schrijven

    /// <summary>
    /// Een storing opslaan (Id 0 = nieuw). Een statuswissel of een andere behandelaar komt vanzelf in de tijdlijn, en
    /// de afsluitdatum volgt de status (opgelost of gesloten = nu, weer open = leeg). Geeft het nummer.
    /// </summary>
    public async Task<int> BewaarAsync(Storing s, int? door, string doorNaam = "")
    {
        var titel = Kort(s.Titel, 200).ReplaceLineEndings(" ");
        var klant = Kort(s.KlantNaam, 200);
        if (klant.Length == 0) throw new InvalidOperationException("Kies de klant.");
        if (titel.Length == 0) throw new InvalidOperationException("Geef de storing een korte titel.");
        if (!StoringStatus.Bestaat(s.Status)) throw new InvalidOperationException("Onbekende status.");
        if ((s.Probleem ?? "").Length > 60000 || (s.Oplossing ?? "").Length > 60000) throw new InvalidOperationException("De tekst is te lang.");
        var nu = DateTime.Now;
        var oud = s.Id == 0 ? null : await StoringAsync(s.Id) ?? throw new InvalidOperationException("Deze storing bestaat niet meer.");
        DateTime? afgesloten = s.Klaar ? oud?.AfgeslotenOp ?? nu : null;

        var gewijzigd = new List<string>();
        if (oud is not null && oud.Status != s.Status) gewijzigd.Add($"Status: {StoringStatus.Naam(oud.Status)} → {StoringStatus.Naam(s.Status)}");
        if (oud is not null && oud.BehandelaarId != s.BehandelaarId)
            gewijzigd.Add(s.BehandelaarId is null ? "Geen behandelaar meer" : $"Behandelaar: {(s.Behandelaar.Length > 0 ? s.Behandelaar : "gewijzigd")}");

        if (_geheugen)
            lock (_slot)
            {
                var g = _storingen.FirstOrDefault(x => x.Id == s.Id);
                if (g is null) _storingen.Add(g = new Storing { Id = _volgend++, AangemeldDoorId = door, AangemeldDoor = doorNaam });
                g.KlantId = s.KlantId; g.KlantNaam = klant; g.ProductId = s.ProductId; g.Machine = Kort(s.Machine, 200); g.ContactId = s.ContactId;
                g.ContactNaam = Kort(s.ContactNaam, 150); g.ContactTelefoon = Kort(s.ContactTelefoon, 60); g.ContactMail = Kort(s.ContactMail, 150);
                g.ProjectId = s.ProjectId; g.ProjectTekst = s.ProjectTekst; g.BehandelaarId = s.BehandelaarId; g.Behandelaar = s.Behandelaar;
                g.Status = s.Status; g.Titel = titel; g.Probleem = s.Probleem ?? ""; g.Oplossing = s.Oplossing ?? ""; g.AangemeldOp = s.AangemeldOp;
                g.AfgeslotenOp = afgesloten; g.GewijzigdOp = nu;
                foreach (var w in gewijzigd) g.Acties.Add(new StoringActie(_volgend++, g.Id, door, doorNaam, nu, w));
                return g.Id;
            }

        if (!await AanwezigAsync()) throw new InvalidOperationException("Storingen_MariaDB.sql is nog niet uitgevoerd.");
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        var id = s.Id;
        const string Zet =
            "`RelatieID` = @klant, `KlantNaam` = @klantnaam, `ProductID` = @product, `Machine` = @machine, `ContactID` = @contact, " +
            "`ContactNaam` = @cnaam, `ContactTelefoon` = @ctel, `ContactMail` = @cmail, `ProjectID` = @project, `BehandelaarID` = @beh, " +
            "`Status` = @status, `Titel` = @titel, `Probleem` = @probleem, `Oplossing` = @oplossing, `AangemeldOp` = @aangemeld, " +
            "`AfgeslotenOp` = @afgesloten, `GewijzigdOp` = @nu, `GewijzigdDoor` = @door";
        await using (var cmd = new MySqlCommand(
            id == 0 ? $"INSERT INTO `Storingen` SET {Zet}, `AangemeldDoor` = @door; SELECT LAST_INSERT_ID();"
                    : $"UPDATE `Storingen` SET {Zet} WHERE `StoringID` = @id; SELECT @id;", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@klant", (object?)s.KlantId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@klantnaam", klant);
            cmd.Parameters.AddWithValue("@product", (object?)s.ProductId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@machine", Kort(s.Machine, 200));
            cmd.Parameters.AddWithValue("@contact", (object?)s.ContactId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@cnaam", Kort(s.ContactNaam, 150));
            cmd.Parameters.AddWithValue("@ctel", Kort(s.ContactTelefoon, 60));
            cmd.Parameters.AddWithValue("@cmail", Kort(s.ContactMail, 150));
            cmd.Parameters.AddWithValue("@project", (object?)s.ProjectId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@beh", (object?)s.BehandelaarId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@status", s.Status);
            cmd.Parameters.AddWithValue("@titel", titel);
            cmd.Parameters.AddWithValue("@probleem", s.Probleem ?? "");
            cmd.Parameters.AddWithValue("@oplossing", string.IsNullOrWhiteSpace(s.Oplossing) ? DBNull.Value : s.Oplossing);
            cmd.Parameters.AddWithValue("@aangemeld", s.AangemeldOp);
            cmd.Parameters.AddWithValue("@afgesloten", (object?)afgesloten ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@nu", nu);
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        foreach (var w in gewijzigd) await ActieAsync(cn, tx, id, door, nu, w);
        await tx.CommitAsync();
        return id;
    }

    private static async Task ActieAsync(MySqlConnection cn, MySqlTransaction? tx, int storingId, int? door, DateTime moment, string tekst)
    {
        await using var cmd = new MySqlCommand(
            "INSERT INTO `StoringActies` (`StoringID`, `WerknemerID`, `Moment`, `Omschrijving`) VALUES (@s, @w, @m, @o)", cn, tx);
        cmd.Parameters.AddWithValue("@s", storingId);
        cmd.Parameters.AddWithValue("@w", (object?)door ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@m", moment);
        cmd.Parameters.AddWithValue("@o", tekst);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Een regel op de tijdlijn: wat er gedaan of geconstateerd is.</summary>
    public async Task ActieToevoegenAsync(int storingId, int? door, string doorNaam, string omschrijving, DateTime? moment = null)
    {
        omschrijving = (omschrijving ?? "").Trim();
        if (omschrijving.Length == 0) throw new InvalidOperationException("Schrijf wat er gedaan of geconstateerd is.");
        if (omschrijving.Length > 20000) throw new InvalidOperationException("De tekst is te lang.");
        var wanneer = moment ?? DateTime.Now;
        if (_geheugen)
        {
            lock (_slot)
                if (_storingen.FirstOrDefault(x => x.Id == storingId) is { } g) g.Acties.Add(new StoringActie(_volgend++, storingId, door, doorNaam, wanneer, omschrijving));
            return;
        }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await ActieAsync(cn, null, storingId, door, wanneer, omschrijving);
    }

    // ------------------------------------------------------------------ onderdelen

    public async Task<List<(int Id, string Naam)>> SoortenAsync()
    {
        if (_geheugen) lock (_slot) return _soorten.OrderBy(s => s.Naam).ToList();
        var lijst = new List<(int, string)>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand("SELECT `SoortID`, `Naam` FROM `StoringOnderdeelSoorten` ORDER BY `Naam`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add((r.GetInt32(0), r.GetString(1)));
        return lijst;
    }

    /// <summary>De typenummers die al eens zijn ingevuld, als voorstel bij het typen.</summary>
    public async Task<List<string>> TypenummersAsync()
    {
        if (_geheugen)
            lock (_slot) return _storingen.SelectMany(s => s.Onderdelen).Select(o => o.Typenummer).Where(t => t.Length > 0)
                                          .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t).ToList();
        var lijst = new List<string>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand("SELECT DISTINCT `Typenummer` FROM `StoringOnderdelen` WHERE `Typenummer` <> '' ORDER BY `Typenummer` LIMIT 1000", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(r.GetString(0));
        return lijst;
    }

    /// <summary>Onderdelen uit eerdere storingen van dezelfde machine: de tweede keer is invullen twee klikken.</summary>
    public async Task<List<StoringOnderdeel>> EerderBijMachineAsync(int productId, int behalveStoring)
    {
        List<StoringOnderdeel> alle;
        if (_geheugen)
            lock (_slot) alle = _storingen.Where(s => s.ProductId == productId && s.Id != behalveStoring).SelectMany(s => s.Onderdelen).ToList();
        else
        {
            alle = new();
            if (!await AanwezigAsync()) return alle;
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT o.`OnderdeelID`, o.`StoringID`, o.`SoortID`, os.`Naam`, o.`MerkID`, o.`MerkNaam`, o.`Typenummer` " +
                "  FROM `StoringOnderdelen` o JOIN `StoringOnderdeelSoorten` os ON os.`SoortID` = o.`SoortID` " +
                "  JOIN `Storingen` s ON s.`StoringID` = o.`StoringID` WHERE s.`ProductID` = @p AND s.`StoringID` <> @b ORDER BY o.`OnderdeelID` DESC LIMIT 200", cn);
            cmd.Parameters.AddWithValue("@p", productId);
            cmd.Parameters.AddWithValue("@b", behalveStoring);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                alle.Add(new StoringOnderdeel(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.IsDBNull(4) ? null : r.GetInt32(4), r.GetString(5), r.GetString(6)));
        }
        return alle.GroupBy(o => (o.SoortId, o.MerkId, o.Typenummer.ToLowerInvariant())).Select(g => g.First()).Take(12).ToList();
    }

    /// <summary>
    /// Een onderdeel bij een storing. De soort is verplicht en mag nieuw zijn: bestaat de naam al in een andere
    /// schrijfwijze ("servo-motor" naast "Servomotor"), dan wordt de bestaande gebruikt. Merk en typenummer mogen leeg.
    /// </summary>
    public async Task OnderdeelToevoegenAsync(int storingId, string soort, int? merkId, string merkNaam, string typenummer)
    {
        soort = Kort(soort, 100).ReplaceLineEndings(" ");
        var sleutel = Genormaliseerd(soort);
        if (sleutel.Length == 0) throw new InvalidOperationException("Vul de soort van het onderdeel in (bijvoorbeeld servomotor of encoder).");
        typenummer = Kort(typenummer, 100).ReplaceLineEndings(" ");
        merkNaam = merkId is null ? "" : Kort(merkNaam, 100);
        if (_geheugen)
        {
            lock (_slot)
            {
                if (_storingen.FirstOrDefault(x => x.Id == storingId) is not { } g) return;
                var s = _soorten.FirstOrDefault(x => Genormaliseerd(x.Naam) == sleutel);
                if (s.Id == 0) _soorten.Add(s = (_volgend++, soort));
                g.Onderdelen.Add(new StoringOnderdeel(_volgend++, storingId, s.Id, s.Naam, merkId, merkNaam, typenummer));
            }
            return;
        }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        // de unieke sleutel op NaamGenormaliseerd vangt twee mensen die tegelijk dezelfde nieuwe soort typen
        await using (var cmd = new MySqlCommand("INSERT IGNORE INTO `StoringOnderdeelSoorten` (`Naam`, `NaamGenormaliseerd`) VALUES (@n, @g)", cn))
        {
            cmd.Parameters.AddWithValue("@n", soort);
            cmd.Parameters.AddWithValue("@g", sleutel);
            await cmd.ExecuteNonQueryAsync();
        }
        await using (var cmd = new MySqlCommand(
            "INSERT INTO `StoringOnderdelen` (`StoringID`, `SoortID`, `MerkID`, `MerkNaam`, `Typenummer`) " +
            "SELECT @s, `SoortID`, @m, @mn, @t FROM `StoringOnderdeelSoorten` WHERE `NaamGenormaliseerd` = @g", cn))
        {
            cmd.Parameters.AddWithValue("@s", storingId);
            cmd.Parameters.AddWithValue("@m", (object?)merkId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@mn", merkNaam);
            cmd.Parameters.AddWithValue("@t", typenummer);
            cmd.Parameters.AddWithValue("@g", sleutel);
            if (await cmd.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Het onderdeel kon niet worden toegevoegd.");
        }
    }

    /// <summary>Een verkeerd toegevoegd onderdeel weghalen.</summary>
    public async Task OnderdeelVerwijderAsync(int storingId, int onderdeelId)
    {
        if (_geheugen) { lock (_slot) _storingen.FirstOrDefault(x => x.Id == storingId)?.Onderdelen.RemoveAll(o => o.Id == onderdeelId); return; }
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `StoringOnderdelen` WHERE `OnderdeelID` = @o AND `StoringID` = @s", cn);
        cmd.Parameters.AddWithValue("@o", onderdeelId);
        cmd.Parameters.AddWithValue("@s", storingId);
        await cmd.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------------ machines van de klant

    /// <summary>De exemplaren (Producten) die bij deze klant staan, nieuwste eerst: type en serienummer.</summary>
    public async Task<List<(int Id, string Tekst)>> MachinesVanKlantAsync(int klantId)
    {
        var lijst = new List<(int, string)>();
        if (_geheugen) { lijst.Add((9001, "MPR-1 93")); lijst.Add((9002, "MPS-2 14")); return lijst; }
        if (!Live) return lijst;
        try
        {
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT p.`ProductenID`, TRIM(CONCAT(COALESCE(n.`ProductName`, ''), ' ', COALESCE(CAST(p.`SerieNummer` AS CHAR), ''))) " +
                "  FROM `Producten` p LEFT JOIN `ProductNames` n ON n.`ProductNameID` = p.`ProductNameID` " +
                " WHERE p.`KlantID` = @k AND COALESCE(p.`isDeleted`, 0) = 0 ORDER BY p.`ProductenID` DESC LIMIT 300", cn);
            cmd.Parameters.AddWithValue("@k", klantId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) lijst.Add((r.GetInt32(0), r.GetString(1)));
        }
        catch (MySqlException) { /* geen producten te lezen: de machine kan dan nog als tekst worden ingevuld */ }
        return lijst;
    }

    // ------------------------------------------------------------------ documenten (filestore, soort 347 en 348)

    public async Task<List<StoringDocument>> DocumentenAsync(int storingId)
    {
        if (_geheugen) lock (_slot) return _documenten.Where(d => d.StoringId == storingId).Select(d => d.D).ToList();
        var lijst = new List<StoringDocument>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT `FileStoreID`, COALESCE(`FileOnly`, `FileNaam`), `StoreType`, `DatumToegevoegd` FROM `FileStore` " +
            $" WHERE `StoreType` IN ({StoreTypeProbleem}, {StoreTypeOplossing}) AND `MasterID` = @id ORDER BY `FileStoreID`", cn);
        cmd.Parameters.AddWithValue("@id", storingId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new StoringDocument(r.GetInt32(0), r.GetString(1), Convert.ToInt32(r.GetValue(2)) == StoreTypeOplossing, r.IsDBNull(3) ? null : r.GetDateTime(3)));
        return lijst;
    }

    public async Task DocumentToevoegenAsync(int storingId, bool bijOplossing, string naam, byte[] inhoud, int? door)
    {
        naam = Path.GetFileName(naam ?? "");
        if (naam.Length == 0) naam = "document";
        if (_geheugen) { lock (_slot) _documenten.Add((storingId, new StoringDocument(_volgend++, naam, bijOplossing, DateTime.Now))); return; }
        // de filestore wil weten van wie het bestand is (FK ToegevoegdDoor -> Werknemers)
        if (door is not int wie) throw new InvalidOperationException("Niet bekend wie je bent; meld je (opnieuw) aan en probeer het nog eens.");
        using var m = new MemoryStream(inhoud);
        await _store.ToevoegenAsync(m, naam, bijOplossing ? StoreTypeOplossing : StoreTypeProbleem, storingId, wie);
    }

    /// <summary>Een verkeerd toegevoegd document wissen; alleen als het bij deze storing hoort.</summary>
    public async Task<bool> DocumentVerwijderAsync(int storingId, int fileStoreId)
    {
        if (_geheugen) lock (_slot) return _documenten.RemoveAll(d => d.StoringId == storingId && d.D.Id == fileStoreId) > 0;
        if ((await DocumentenAsync(storingId)).All(d => d.Id != fileStoreId)) return false;
        await _store.VerwijderAsync(fileStoreId);
        return true;
    }
}
