using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Een aanvraag voor vrije dagen. <see cref="Van"/> en <see cref="Tot"/> zijn dagen (tot en met); de eerste dag kan
/// pas 's middags beginnen (<see cref="VanMiddag"/>) en de laatste na de ochtend ophouden (<see cref="TotOchtend"/>).
/// </summary>
public record VerlofAanvraag(int Id, int WerknemerId, string Soort, DateTime Van, bool VanMiddag, DateTime Tot, bool TotOchtend,
                             string Toelichting, string Status, DateTime Aangevraagd)
{
    public int? IngevoerdDoor { get; init; }
    public int? BeoordeeldDoor { get; init; }
    public DateTime? BeoordeeldOp { get; init; }
    public string Reden { get; init; } = "";

    /// <summary>Werkdagen (zonder weekend en feestdagen), een halve dag telt als 0,5.</summary>
    public double Dagen => Verlof.Werkdagen(this, Van, Tot);

    /// <summary>Telt mee als afwezigheid: in aanvraag of goedgekeurd.</summary>
    public bool Telt => Status is Verlof.Aangevraagd or Verlof.Goedgekeurd;

    /// <summary>Welk deel van deze dag vrij is: 0 = niets, 1 = de hele dag, 2 = alleen de ochtend, 3 = alleen de middag.</summary>
    public int Deel(DateTime dag)
    {
        dag = dag.Date;
        if (dag < Van.Date || dag > Tot.Date) return 0;
        var ochtend = !(dag == Van.Date && VanMiddag);
        var middag = !(dag == Tot.Date && TotOchtend);
        return ochtend && middag ? 1 : ochtend ? 2 : middag ? 3 : 0;
    }

    public bool Overlapt(DateTime van, DateTime tot) => Van.Date <= tot.Date && Tot.Date >= van.Date;
}

/// <summary>
/// Verlof (Werknemers ▸ Verlof, <c>/verlof</c>; wens gebruiker 28-11-2026): vrije dagen aanvragen, beoordelen en een kalender
/// van wie wanneer weg is. Beoordelen mag wie het recht MagVerlofGoedkeuren heeft, of Directie
/// (<see cref="HuidigeGebruiker.MagVerlofGoedkeuren"/>). Stap 2, het doorgeven van een goedgekeurde aanvraag aan de
/// loonadministratie (Loket), is nog niet gebouwd. Tabel: Verlof_MariaDB.sql. Met <c>Verlof:Geheugen</c> staat alles in
/// het geheugen (lokaal testen).
/// </summary>
public class Verlof
{
    public const string Aangevraagd = "Aangevraagd", Goedgekeurd = "Goedgekeurd", Afgewezen = "Afgewezen", Ingetrokken = "Ingetrokken";

    public static readonly string[] Soorten = { "Vakantie", "Bijzonder verlof", "Onbetaald verlof" };

    private readonly string? _cs;
    private readonly bool _geheugen;
    private bool _aanwezig;
    private readonly object _slot = new();
    private readonly List<VerlofAanvraag> _lijst = new();

    public Verlof(IConfiguration config)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Verlof:Geheugen");
        if (_geheugen)
        {
            // een paar proefregels, zodat de kalender lokaal iets laat zien
            var ma = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
            _lijst.Add(new(1, 1, "Vakantie", ma.AddDays(7), false, ma.AddDays(11), false, "Wintersport", Goedgekeurd, DateTime.Now.AddDays(-10)) { BeoordeeldDoor = 2, BeoordeeldOp = DateTime.Now.AddDays(-9) });
            _lijst.Add(new(2, 3, "Vakantie", ma.AddDays(9), true, ma.AddDays(15), false, "", Aangevraagd, DateTime.Now.AddDays(-1)));
            _lijst.Add(new(3, 4, "Bijzonder verlof", ma.AddDays(2), false, ma.AddDays(2), true, "Tandarts", Goedgekeurd, DateTime.Now.AddDays(-3)) { BeoordeeldDoor = 2, BeoordeeldOp = DateTime.Now.AddDays(-3) });
        }
    }

    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");
    public bool Beschikbaar => _geheugen || Live;
    /// <summary>De proefstand (Verlof:Geheugen): niets gaat naar de database, en het scherm stuurt dan ook geen meldingen.</summary>
    public bool Proef => _geheugen;

    /// <summary>Een ander scherm heeft iets gewijzigd: de kalender opnieuw lezen.</summary>
    public event Action? Gewijzigd;
    private void Seintje() { try { Gewijzigd?.Invoke(); } catch { /* een scherm dat net sluit mag de rest niet tegenhouden */ } }

    /// <summary>Staat de tabel Verlofaanvragen er (Verlof_MariaDB.sql gedraaid)?</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen) return true;
        if (_aanwezig || !Live) return _aanwezig;
        return _aanwezig = await ScalarAsync(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Verlofaanvragen'") > 0;
    }

    // ------------------------------------------------------------------ werkdagen en feestdagen

    private static readonly Dictionary<int, Dictionary<DateTime, string>> _feest = new();

    /// <summary>De feestdagen van een jaar waarop niet gewerkt wordt (Nieuwjaar, Pasen, Koningsdag, Hemelvaart, Pinksteren, Kerst).</summary>
    public static IReadOnlyDictionary<DateTime, string> Feestdagen(int jaar)
    {
        lock (_feest)
        {
            if (_feest.TryGetValue(jaar, out var al)) return al;
            // Pasen (Gregoriaans, methode van Meeus/Jones/Butcher)
            int a = jaar % 19, b = jaar / 100, c = jaar % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
            var pasen = new DateTime(jaar, (h + l - 7 * m + 114) / 31, (h + l - 7 * m + 114) % 31 + 1);
            var koningsdag = new DateTime(jaar, 4, 27);
            if (koningsdag.DayOfWeek == DayOfWeek.Sunday) koningsdag = koningsdag.AddDays(-1);
            var dagen = new Dictionary<DateTime, string>
            {
                [new DateTime(jaar, 1, 1)] = "Nieuwjaarsdag",
                [pasen] = "Eerste paasdag",
                [pasen.AddDays(1)] = "Tweede paasdag",
                [koningsdag] = "Koningsdag",
                [pasen.AddDays(39)] = "Hemelvaartsdag",
                [pasen.AddDays(49)] = "Eerste pinksterdag",
                [pasen.AddDays(50)] = "Tweede pinksterdag",
                [new DateTime(jaar, 12, 25)] = "Eerste kerstdag",
                [new DateTime(jaar, 12, 26)] = "Tweede kerstdag",
            };
            return _feest[jaar] = dagen;
        }
    }

    public static string? Feestdag(DateTime dag) => Feestdagen(dag.Year).TryGetValue(dag.Date, out var naam) ? naam : null;

    public static bool IsWerkdag(DateTime dag) => dag.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && Feestdag(dag) is null;

    /// <summary>De werkdagen van een aanvraag die binnen van–tot vallen (voor een telling per jaar); een halve dag = 0,5.</summary>
    public static double Werkdagen(VerlofAanvraag a, DateTime van, DateTime tot)
    {
        var begin = a.Van.Date > van.Date ? a.Van.Date : van.Date;
        var eind = a.Tot.Date < tot.Date ? a.Tot.Date : tot.Date;
        double som = 0;
        for (var d = begin; d <= eind && (d - begin).Days < 1000; d = d.AddDays(1))
            if (IsWerkdag(d)) som += a.Deel(d) switch { 1 => 1, 2 or 3 => 0.5, _ => 0 };
        return som;
    }

    // ------------------------------------------------------------------ lezen

    private const string Kolommen =
        "`VerlofID`, `WerknemerID`, `Soort`, `Van`, `VanMiddag`, `Tot`, `TotOchtend`, `Toelichting`, `Status`, `Aangevraagd`, " +
        "`IngevoerdDoor`, `BeoordeeldDoor`, `BeoordeeldOp`, `Reden`";

    private static VerlofAanvraag Lees(MySqlDataReader r) =>
        new(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetDateTime(3).Date, Convert.ToInt32(r.GetValue(4)) != 0,
            r.GetDateTime(5).Date, Convert.ToInt32(r.GetValue(6)) != 0, r.GetString(7), r.GetString(8), r.GetDateTime(9))
        {
            IngevoerdDoor = r.IsDBNull(10) ? null : r.GetInt32(10),
            BeoordeeldDoor = r.IsDBNull(11) ? null : r.GetInt32(11),
            BeoordeeldOp = r.IsDBNull(12) ? null : r.GetDateTime(12),
            Reden = r.IsDBNull(13) ? "" : r.GetString(13),
        };

    private async Task<List<VerlofAanvraag>> LijstAsync(string waar, string volgorde, params (string Naam, object? Waarde)[] p)
    {
        var lijst = new List<VerlofAanvraag>();
        if (!await AanwezigAsync()) return lijst;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand($"SELECT {Kolommen} FROM `Verlofaanvragen` WHERE {waar} ORDER BY {volgorde} LIMIT 2000", cn);
        foreach (var (naam, waarde) in p) cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(Lees(r));
        return lijst;
    }

    /// <summary>Alle aanvragen (elke status) die de periode van–tot raken, van iedereen.</summary>
    public async Task<List<VerlofAanvraag>> TussenAsync(DateTime van, DateTime tot)
    {
        if (_geheugen) lock (_slot) return _lijst.Where(a => a.Overlapt(van, tot)).OrderBy(a => a.Van).ToList();
        return await LijstAsync("`Van` <= @t AND `Tot` >= @v", "`Van`, `VerlofID`", ("@v", van.Date), ("@t", tot.Date));
    }

    /// <summary>De aanvragen van één werknemer, nieuwste periode eerst.</summary>
    public async Task<List<VerlofAanvraag>> VanWerknemerAsync(int werknemerId)
    {
        if (_geheugen) lock (_slot) return _lijst.Where(a => a.WerknemerId == werknemerId).OrderByDescending(a => a.Van).ToList();
        return await LijstAsync("`WerknemerID` = @w", "`Van` DESC, `VerlofID` DESC", ("@w", werknemerId));
    }

    /// <summary>Wat nog beoordeeld moet worden, vroegste periode eerst.</summary>
    public async Task<List<VerlofAanvraag>> OpenstaandAsync()
    {
        if (_geheugen) lock (_slot) return _lijst.Where(a => a.Status == Aangevraagd).OrderBy(a => a.Van).ToList();
        return await LijstAsync("`Status` = @s", "`Van`, `VerlofID`", ("@s", Aangevraagd));
    }

    public async Task<VerlofAanvraag?> GetAsync(int id)
    {
        if (_geheugen) lock (_slot) return _lijst.FirstOrDefault(a => a.Id == id);
        return (await LijstAsync("`VerlofID` = @id", "`VerlofID`", ("@id", id))).FirstOrDefault();
    }

    // ------------------------------------------------------------------ wijzigen

    /// <summary>
    /// Een nieuwe aanvraag. Gooit een <see cref="InvalidOperationException"/> met een leesbare tekst als hij niet kan:
    /// einde voor begin, geen enkele werkdag, of overlap met een eigen aanvraag die nog loopt of is goedgekeurd.
    /// </summary>
    public async Task<int> VraagAanAsync(int werknemerId, string soort, DateTime van, bool vanMiddag, DateTime tot, bool totOchtend,
                                         string toelichting, int? ingevoerdDoor)
    {
        van = van.Date; tot = tot.Date;
        if (!Soorten.Contains(soort)) soort = Soorten[0];
        toelichting = (toelichting ?? "").Trim();
        if (toelichting.Length > 500) toelichting = toelichting[..500];
        if (tot < van) throw new InvalidOperationException("De laatste dag ligt voor de eerste dag.");
        if ((tot - van).Days > 366) throw new InvalidOperationException("Een aanvraag kan hooguit een jaar lang zijn.");
        var nieuw = new VerlofAanvraag(0, werknemerId, soort, van, vanMiddag, tot, totOchtend, toelichting, Aangevraagd, DateTime.Now) { IngevoerdDoor = ingevoerdDoor };
        if (nieuw.Dagen <= 0) throw new InvalidOperationException("In deze periode valt geen enkele werkdag (weekend, feestdag, of ochtend en middag sluiten elkaar uit).");
        await ControleerOverlapAsync(nieuw);
        int id;
        if (_geheugen)
            lock (_slot) { id = (_lijst.Count == 0 ? 0 : _lijst.Max(a => a.Id)) + 1; _lijst.Add(nieuw with { Id = id }); }
        else
            id = await ScalarAsync(
                "INSERT INTO `Verlofaanvragen` (`WerknemerID`, `Soort`, `Van`, `VanMiddag`, `Tot`, `TotOchtend`, `Toelichting`, `Status`, `IngevoerdDoor`) " +
                "VALUES (@w, @s, @v, @vm, @t, @to, @tx, @st, @door); SELECT LAST_INSERT_ID();",
                ("@w", werknemerId), ("@s", soort), ("@v", van), ("@vm", vanMiddag ? 1 : 0), ("@t", tot), ("@to", totOchtend ? 1 : 0),
                ("@tx", toelichting), ("@st", Aangevraagd), ("@door", ingevoerdDoor));
        Seintje();
        return id;
    }

    /// <summary>Gooit als de aanvraag een dag(deel) raakt van ander verlof van dezelfde werknemer dat loopt of is goedgekeurd.</summary>
    private async Task ControleerOverlapAsync(VerlofAanvraag nieuw)
    {
        foreach (var a in (await VanWerknemerAsync(nieuw.WerknemerId)).Where(a => a.Id != nieuw.Id && a.Telt && a.Overlapt(nieuw.Van, nieuw.Tot)))
            for (var d = nieuw.Van; d <= nieuw.Tot; d = d.AddDays(1))
            {
                int een = a.Deel(d), twee = nieuw.Deel(d);
                if (een != 0 && twee != 0 && (een == 1 || twee == 1 || een == twee))
                    throw new InvalidOperationException($"Er staat al verlof op {d:d-M-yyyy} ({a.Status.ToLowerInvariant()}).");
            }
    }

    /// <summary>
    /// De periode van een aanvraag wijzigen (slepen in de kalender, 4-12-2026); alleen zolang hij nog openstaat. De
    /// halve dagen (vanaf de middag, tot de middag) blijven zoals ze waren. Zelfde controles als bij aanvragen: gooit een
    /// <see cref="InvalidOperationException"/> met een leesbare tekst. False = hij stond niet meer open.
    /// </summary>
    public async Task<bool> VerschuifAsync(int id, DateTime van, DateTime tot)
    {
        van = van.Date; tot = tot.Date;
        var oud = await GetAsync(id);
        if (oud is null || oud.Status != Aangevraagd) return false;
        if (tot < van) throw new InvalidOperationException("De laatste dag ligt voor de eerste dag.");
        if ((tot - van).Days > 366) throw new InvalidOperationException("Een aanvraag kan hooguit een jaar lang zijn.");
        var nieuw = oud with { Van = van, Tot = tot };
        if (nieuw.Dagen <= 0) throw new InvalidOperationException("In deze periode valt geen enkele werkdag (weekend, feestdag, of ochtend en middag sluiten elkaar uit).");
        await ControleerOverlapAsync(nieuw);
        bool gelukt;
        if (_geheugen)
            lock (_slot)
            {
                var i = _lijst.FindIndex(a => a.Id == id && a.Status == Aangevraagd);
                gelukt = i >= 0;
                if (gelukt) _lijst[i] = _lijst[i] with { Van = van, Tot = tot };
            }
        else
            gelukt = await RijenAsync(
                "UPDATE `Verlofaanvragen` SET `Van` = @v, `Tot` = @t WHERE `VerlofID` = @id AND `Status` = @open",
                ("@v", van), ("@t", tot), ("@id", id), ("@open", Aangevraagd)) > 0;
        if (gelukt) Seintje();
        return gelukt;
    }

    /// <summary>Goedkeuren of afwijzen; alleen een aanvraag die nog openstaat. False = hij stond niet meer open.</summary>
    public async Task<bool> BeoordeelAsync(int id, bool goedkeuren, int? door, string reden)
    {
        reden = (reden ?? "").Trim();
        if (reden.Length > 500) reden = reden[..500];
        var status = goedkeuren ? Goedgekeurd : Afgewezen;
        bool gelukt;
        if (_geheugen)
            lock (_slot)
            {
                var i = _lijst.FindIndex(a => a.Id == id && a.Status == Aangevraagd);
                gelukt = i >= 0;
                if (gelukt) _lijst[i] = _lijst[i] with { Status = status, BeoordeeldDoor = door, BeoordeeldOp = DateTime.Now, Reden = reden };
            }
        else
            gelukt = await RijenAsync(
                "UPDATE `Verlofaanvragen` SET `Status` = @s, `BeoordeeldDoor` = @d, `BeoordeeldOp` = NOW(), `Reden` = @r WHERE `VerlofID` = @id AND `Status` = @open",
                ("@s", status), ("@d", door), ("@r", reden), ("@id", id), ("@open", Aangevraagd)) > 0;
        if (gelukt) Seintje();
        return gelukt;
    }

    /// <summary>Intrekken: een aanvraag die nog openstaat of al is goedgekeurd. False = dat kon niet meer.</summary>
    public async Task<bool> TrekInAsync(int id, int? door, string reden)
    {
        reden = (reden ?? "").Trim();
        if (reden.Length > 500) reden = reden[..500];
        bool gelukt;
        if (_geheugen)
            lock (_slot)
            {
                var i = _lijst.FindIndex(a => a.Id == id && a.Telt);
                gelukt = i >= 0;
                if (gelukt) _lijst[i] = _lijst[i] with { Status = Ingetrokken, Reden = reden };
            }
        else
            gelukt = await RijenAsync(
                "UPDATE `Verlofaanvragen` SET `Status` = @s, `Reden` = @r WHERE `VerlofID` = @id AND `Status` IN (@a, @g)",
                ("@s", Ingetrokken), ("@r", reden), ("@id", id), ("@a", Aangevraagd), ("@g", Goedgekeurd)) > 0;
        if (gelukt) Seintje();
        return gelukt;
    }

    // ------------------------------------------------------------------ hulp

    private async Task<int> ScalarAsync(string sql, params (string Naam, object? Waarde)[] p)
    {
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(sql, cn);
        foreach (var (naam, waarde) in p) cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync() ?? 0);
    }

    private async Task<int> RijenAsync(string sql, params (string Naam, object? Waarde)[] p)
    {
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(sql, cn);
        foreach (var (naam, waarde) in p) cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync();
    }
}
