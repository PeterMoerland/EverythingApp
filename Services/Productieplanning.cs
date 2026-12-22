using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Orders tussen MDE en MPR, stap 3: productieplanning (voorstel 21-12-2026, besluiten Peter). Script Productieplanning_MariaDB.sql.
///   - Productieorder per serie (Productieorders): bouw N van een producttype, start- en klaardatum, voor verkooporderregels
///     (ProductieorderRegels) of voor de eigen voorraad. Starten maakt de exemplaren aan (Producten.ProductieorderID).
///   - Behoefte per type: open orderregels met herkomst "uit voorraad" waarvan het artikel een producttype heeft
///     (ProductNameExtra.ArtikelID), niet gedekt door een productieorder; daarop eerst de vrije exemplaren en lopende
///     voorraadorders; wat overblijft = voorstel per regel. Daarna de gewenste voorraad per type (ProductNameExtra).
///   - Halffabricaten mee plannen: bij het maken van een productieorder via de stuklijst (ProductSamenstelling) eigen
///     productieorders (OuderID) voor wat niet op voorraad is, tot 4 niveaus diep, klaar een werkdag voor de start van de ouder.
///   - Doorlooptijd per type: werkdagen voor de eerste plus extra per volgend exemplaar (standaard 10 als niets is ingevuld).
///   - Planbord: groep "Productie MPR", een rij per productieorder (halffabricaten eronder) met een balk van start tot klaar.
///     Wie de balk schuift, verschuift de productieorder (bij het laden van het scherm overgenomen).
/// Vrije voorraad = exemplaren zonder klant (zoals bij de pakbon), niet ingebouwd, niet afgekeurd of geleverd, niet op een
/// pakbon, en niet van een productieorder die nog loopt.
/// </summary>
public class Productieplanning
{
    public const string Gepland = "gepland", Gestart = "gestart", Klaar = "klaar", Vervallen = "vervallen";
    public const int StandaardDoorlooptijd = 10;
    private const string PlanbordGroep = "Productie MPR";
    private const int MaxNiveaus = 4;

    private readonly string? _cs;
    private readonly IProductRepository _producten;
    private readonly Planbord _planbord;
    private readonly ILokatieRepository _lokaties;
    private readonly ExemplaarVoorraad _voorraad;
    private readonly ILogger<Productieplanning> _log;
    private bool _aanwezig;
    private int? _bv;

    public Productieplanning(IConfiguration config, IProductRepository producten, Planbord planbord, ILokatieRepository lokaties,
                             ExemplaarVoorraad voorraad, ILogger<Productieplanning> log)
    {
        _lokaties = lokaties; _voorraad = voorraad;
        _cs = config.GetConnectionString("MDE");
        _producten = producten; _planbord = planbord; _log = log;
    }

    public bool Database => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();
    private static int? IN(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    private static DateOnly? DT(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(i)));
    private static object D(DateOnly? d) => d is DateOnly x ? x.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
    private static DateOnly Vandaag => DateOnly.FromDateTime(DateTime.Today);

    public async Task<bool> AanwezigAsync()
    {
        if (_aanwezig) return true;
        if (!Database) return false;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('Productieorders', 'ProductieorderRegels')) " +
                "     + (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() " +
                "         AND ((TABLE_NAME = 'Producten' AND COLUMN_NAME = 'ProductieorderID') OR (TABLE_NAME = 'ProductNameExtra' AND COLUMN_NAME = 'DoorlooptijdDagen')))", cn);
            _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 4;
        }
        catch { }
        return _aanwezig;
    }

    /// <summary>De bouwende BV (MPR) voor wie buiten de planning vraagt, bv. de materiaallijst; null = onbekend.</summary>
    public async Task<int?> BouwendeBvAsync()
    {
        if (!Database) return null;
        try { await using var cn = await OpenAsync(); return await BvAsync(cn); }
        catch { return null; }
    }

    /// <summary>De artikelen van de producttypen (ProductNameExtra.ArtikelID): de halffabricaten waar het uitklappen van een
    /// stuklijst voor de materiaallijst stopt (Services/StuklijstMateriaal).</summary>
    public async Task<HashSet<int>> HalffabricaatArtikelenAsync()
    {
        var set = new HashSet<int>();
        if (!Database) return set;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand("SELECT DISTINCT `ArtikelID` FROM `ProductNameExtra` WHERE `ArtikelID` IS NOT NULL", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) set.Add(Convert.ToInt32(r.GetValue(0)));
        }
        catch (MySqlException) { }      // kolom ArtikelID ontbreekt nog: dan geen halffabricaten
        return set;
    }

    /// <summary>De bouwende BV: de eigen BV met afkorting MPR.</summary>
    private async Task<int?> BvAsync(MySqlConnection cn)
    {
        if (_bv is not null) return _bv;
        await using var cmd = new MySqlCommand("SELECT `id_supplier` FROM `Relations` WHERE `Afkorting` = 'MPR' AND COALESCE(`Werkmaatschappij`, 0) <> 0 LIMIT 1", cn);
        var v = await cmd.ExecuteScalarAsync();
        _bv = v is null or DBNull ? null : Convert.ToInt32(v);
        return _bv;
    }

    // ================================================================ werkdagen

    public static DateOnly WerkdagenTerug(DateOnly d, int dagen)
    {
        while (dagen > 0) { d = d.AddDays(-1); if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) dagen--; }
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(-1);
        return d;
    }

    public static DateOnly WerkdagenVooruit(DateOnly d, int dagen)
    {
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        while (dagen > 0) { d = d.AddDays(1); if (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)) dagen--; }
        return d;
    }

    // ================================================================ typen

    public class Producttype
    {
        public int Id { get; init; }
        public string Naam { get; init; } = "";
        public string Omschrijving { get; init; } = "";
        public int? ArtikelId { get; init; }
        public int? GewensteVoorraad { get; set; }
        public int? DoorlooptijdDagen { get; set; }
        public decimal? DagenPerStuk { get; set; }
        /// <summary>Op voorraad bij MPR: de voorraad van het artikel op plekken van MPR (sinds ExemplaarVoorraad, 21-12-2026);
        /// een type zonder artikel: de vrije exemplaren zonder klant (zie de klasse).</summary>
        public int Vrij { get; set; }
        /// <summary>Vaste voorraadplek (ProductNameExtra.VoorraadLocationID).</summary>
        public int? VastePlek { get; set; }
        public string VastePlekNaam { get; set; } = "";
        /// <summary>In lopende productieorders voor de voorraad (gepland of gestart, zonder orderregels en zonder ouder).</summary>
        public int LopendVoorraad { get; set; }
        public List<(int Onderdeel, int Aantal)> Stuklijst { get; } = new();

        /// <summary>Werkdagen om <paramref name="aantal"/> te bouwen.</summary>
        public int Doorlooptijd(int aantal)
            => (DoorlooptijdDagen ?? StandaardDoorlooptijd) + (int)Math.Ceiling((DagenPerStuk ?? 0) * Math.Max(0, aantal - 1));
    }

    /// <summary>Alle producttypen met hun instellingen, vrije voorraad, lopende voorraadorders en stuklijst.</summary>
    public async Task<Dictionary<int, Producttype>> TypenAsync()
    {
        var uit = new Dictionary<int, Producttype>();
        if (!await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT n.`ProductNameID`, COALESCE(n.`ProductName`, ''), COALESCE(n.`Omschrijving`, ''), x.`ArtikelID`, x.`GewensteVoorraad`, " +
            "       x.`DoorlooptijdDagen`, x.`DagenPerStuk` " +
            "  FROM `ProductNames` n LEFT JOIN `ProductNameExtra` x ON x.`ProductNameID` = n.`ProductNameID` ORDER BY n.`ProductName`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                uit[r.GetInt32(0)] = new Producttype
                {
                    Id = r.GetInt32(0), Naam = S(r, 1), Omschrijving = S(r, 2), ArtikelId = IN(r, 3), GewensteVoorraad = IN(r, 4),
                    DoorlooptijdDagen = IN(r, 5), DagenPerStuk = r.IsDBNull(6) ? null : Convert.ToDecimal(r.GetValue(6)),
                };

        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductNameID`, COUNT(*) FROM `Producten` p " +
            "  LEFT JOIN `ProductStatus` s ON s.`ProductStatusID` = p.`ProductStatusID` " +
            "  LEFT JOIN `Productieorders` po ON po.`ProductieorderID` = p.`ProductieorderID` " +
            " WHERE COALESCE(p.`isDeleted`, 0) = 0 AND p.`ParentProductenID` IS NULL AND p.`KlantID` IS NULL " +
            "   AND UPPER(COALESCE(s.`StatusShort`, '')) NOT IN ('FAILED', 'GELEVERD') " +
            "   AND (p.`ProductieorderID` IS NULL OR po.`Status` IN ('klaar', 'vervallen')) " +
            "   AND NOT EXISTS (SELECT 1 FROM `PakbonItemProducten` x JOIN `PakbonItem` pi ON pi.`PakbonItemID` = x.`PakbonItemID` " +
            "                   JOIN `Pakbonnen` pb ON pb.`PakbonID` = pi.`PakbonID` AND COALESCE(pb.`Deleted`, 0) = 0 WHERE x.`ProductenID` = p.`ProductenID`) " +
            " GROUP BY p.`ProductNameID`", cn))
        {
            try
            {
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) if (uit.TryGetValue(r.GetInt32(0), out var t)) t.Vrij = Convert.ToInt32(r.GetValue(1));
            }
            catch (MySqlException ex) { _log.LogWarning(ex, "Vrije exemplaren niet geteld"); }   // zonder stap 2 geen PakbonItemProducten
        }

        // Wens Peter 21-12-2026: de voorraad van een halffabricaat of robot zit in het artikel (bak = plek van MPR).
        if (await _voorraad.AanwezigAsync())
        {
            var bv = await BvAsync(cn);
            var boom = await _lokaties.BoomAsync();
            var plekken = await _voorraad.VastePlekkenAsync();
            foreach (var t in uit.Values)
                if (plekken.TryGetValue(t.Id, out var pl)) { t.VastePlek = pl; t.VastePlekNaam = boom.Leesbaar(pl); }
            var artikelen = uit.Values.Where(t => t.ArtikelId is not null).Select(t => t.ArtikelId!.Value).Distinct().ToList();
            if (artikelen.Count > 0 && bv is int b)
            {
                var stand = new Dictionary<int, decimal>();
                await using (var cmd = new MySqlCommand(
                    $"SELECT `ArtikelID`, `LocationID`, SUM(`Mutatie`) FROM `VoorraadMutaties` WHERE `LocationID` IS NOT NULL AND `ArtikelID` IN ({string.Join(",", artikelen)}) " +
                    " GROUP BY `ArtikelID`, `LocationID`", cn))
                await using (var r = await cmd.ExecuteReaderAsync())
                    while (await r.ReadAsync())
                        if (boom.Bv(r.GetInt32(1)).Id == b)
                            stand[r.GetInt32(0)] = stand.GetValueOrDefault(r.GetInt32(0)) + Convert.ToDecimal(r.GetValue(2));
                foreach (var t in uit.Values.Where(t => t.ArtikelId is not null))
                    t.Vrij = (int)Math.Max(0, Math.Floor(stand.GetValueOrDefault(t.ArtikelId!.Value)));
            }
        }

        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductNameID`, SUM(p.`Aantal` - COALESCE((SELECT SUM(r.`Aantal`) FROM `ProductieorderRegels` r WHERE r.`ProductieorderID` = p.`ProductieorderID`), 0)) " +
            "  FROM `Productieorders` p WHERE p.`Status` IN ('gepland', 'gestart') AND p.`OuderID` IS NULL GROUP BY p.`ProductNameID`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) if (uit.TryGetValue(r.GetInt32(0), out var t)) t.LopendVoorraad = Math.Max(0, Convert.ToInt32(r.GetValue(1)));

        await using (var cmd = new MySqlCommand("SELECT `ProductNameID`, `OnderdeelNameID`, SUM(`Aantal`) FROM `ProductSamenstelling` GROUP BY `ProductNameID`, `OnderdeelNameID`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                if (uit.TryGetValue(r.GetInt32(0), out var t) && r.GetInt32(1) != t.Id) t.Stuklijst.Add((r.GetInt32(1), Convert.ToInt32(r.GetValue(2))));
        return uit;
    }

    /// <summary>Gewenste voorraad en doorlooptijd van een type bewaren (ProductNameExtra; de rij komt erbij als hij er nog niet is).</summary>
    public async Task BewaarTypeAsync(int typeId, int? gewenst, int? doorlooptijd, decimal? perStuk)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO `ProductNameExtra` (`ProductNameID`, `GewensteVoorraad`, `DoorlooptijdDagen`, `DagenPerStuk`) VALUES (@t, @g, @d, @p) " +
            "ON DUPLICATE KEY UPDATE `GewensteVoorraad` = @g, `DoorlooptijdDagen` = @d, `DagenPerStuk` = @p", cn);
        cmd.Parameters.AddWithValue("@t", typeId);
        cmd.Parameters.AddWithValue("@g", (object?)(gewenst is > 0 ? gewenst : null) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@d", (object?)(doorlooptijd is > 0 ? doorlooptijd : null) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@p", (object?)(perStuk is > 0 ? perStuk : null) ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    // ================================================================ behoefte en voorstellen

    public record Vraag(int RegelId, int TypeId, string Ordernummer, string Klant, int? KlantId, int Open, DateOnly? Uiterlijk);

    public record Voorstel(int TypeId, string Type, int Aantal, DateOnly? Uiterlijk, DateOnly Start, DateOnly Klaar, bool TeLaat,
                           string Voor, IReadOnlyList<(int RegelId, int Aantal)> Regels);

    /// <summary>Open orderregels per type (uit voorraad, nog niet geleverd, niet gedekt door een productieorder) bij MPR.</summary>
    private async Task<List<Vraag>> VraagAsync(MySqlConnection cn)
    {
        var lijst = new List<Vraag>();
        var bv = await BvAsync(cn);
        await using var cmd = new MySqlCommand(
            "SELECT * FROM (" +
            "SELECT g.`RegelID`, x.`ProductNameID`, o.`Ordernummer`, COALESCE(k.`name`, '') AS klant, o.`KlantID`, g.`Aantal` AS aantal, " +
            "       COALESCE((SELECT SUM(pi.`Aantal`) FROM `VerkoopOrderKoppelingen` kk JOIN `PakbonItem` pi ON pi.`PakbonItemID` = kk.`DoelID` " +
            "                  JOIN `Pakbonnen` pb ON pb.`PakbonID` = pi.`PakbonID` AND COALESCE(pb.`Deleted`, 0) = 0 " +
            "                 WHERE kk.`RegelID` = g.`RegelID` AND kk.`Soort` = 'pakbon'), 0) AS geleverd, " +
            "       COALESCE((SELECT SUM(pr.`Aantal`) FROM `ProductieorderRegels` pr JOIN `Productieorders` p ON p.`ProductieorderID` = pr.`ProductieorderID` " +
            "                 WHERE pr.`VerkoopOrderRegelID` = g.`RegelID` AND p.`Status` <> 'vervallen'), 0) AS gedekt, " +
            "       COALESCE(g.`ToegezegdOp`, g.`GevraagdOp`) AS datum " +
            "  FROM `VerkoopOrderRegels` g " +
            "  JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID` " +
            "  JOIN `ProductNameExtra` x ON x.`ArtikelID` = g.`ArtikelID` " +
            "  LEFT JOIN `Relations` k ON k.`id_supplier` = o.`KlantID` " +
            " WHERE o.`Status` = 'open' AND g.`Geannuleerd` = 0 AND g.`Herkomst` = 'voorraad' " + (bv is not null ? "AND o.`BvID` = @bv " : "") +
            ") t WHERE t.aantal - t.geleverd - t.gedekt > 0 ORDER BY t.datum IS NULL, t.datum, t.`RegelID`", cn);
        cmd.Parameters.AddWithValue("@bv", bv ?? 0);
        try
        {
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var open = (int)Math.Ceiling(Convert.ToDecimal(r.GetValue(5)) - Convert.ToDecimal(r.GetValue(6)) - Convert.ToDecimal(r.GetValue(7)));
                lijst.Add(new Vraag(r.GetInt32(0), r.GetInt32(1), S(r, 2), S(r, 3), IN(r, 4), open, DT(r, 8)));
            }
        }
        catch (MySqlException ex) { _log.LogWarning(ex, "Vraag uit verkooporders niet gelezen"); }   // stap 1 of 2 nog niet gedraaid
        return lijst;
    }

    /// <summary>
    /// Voorstellen per type: eerst de orderregels op datum (vrije voorraad en lopende voorraadorders dekken eerst), dan de
    /// gewenste voorraad. Halffabricaten staan hier niet in: die komen bij het maken van de productieorder vanzelf mee.
    /// </summary>
    public async Task<List<Voorstel>> VoorstellenAsync(Dictionary<int, Producttype>? typen = null)
    {
        var uit = new List<Voorstel>();
        if (!await AanwezigAsync()) return uit;
        typen ??= await TypenAsync();
        List<Vraag> vraag;
        await using (var cn = await OpenAsync()) vraag = await VraagAsync(cn);

        var beschikbaar = typen.Values.ToDictionary(t => t.Id, t => t.Vrij + t.LopendVoorraad);
        foreach (var v in vraag)
        {
            if (!typen.TryGetValue(v.TypeId, out var t)) continue;
            var uitVoorraad = Math.Min(v.Open, beschikbaar[t.Id]);
            beschikbaar[t.Id] -= uitVoorraad;
            var bouw = v.Open - uitVoorraad;
            if (bouw <= 0) continue;
            uit.Add(Maak(t, bouw, v.Uiterlijk, $"{v.Ordernummer} · {v.Klant}", new[] { (v.RegelId, bouw) }));
        }
        foreach (var t in typen.Values.Where(t => t.GewensteVoorraad is > 0))
        {
            var tekort = t.GewensteVoorraad!.Value - beschikbaar[t.Id];
            if (tekort > 0) uit.Add(Maak(t, tekort, null, "voorraad", Array.Empty<(int, int)>()));
        }
        return uit.OrderBy(v => v.Start).ThenBy(v => v.Type).ToList();
    }

    private static Voorstel Maak(Producttype t, int aantal, DateOnly? uiterlijk, string voor, IReadOnlyList<(int, int)> regels)
    {
        var (start, klaar, teLaat) = Datums(t, aantal, uiterlijk);
        return new Voorstel(t.Id, t.Naam, aantal, uiterlijk, start, klaar, teLaat, voor, regels);
    }

    /// <summary>Start = uiterlijk klaar min de doorlooptijd; ligt dat voor vandaag, dan vandaag en is hij te laat.</summary>
    private static (DateOnly Start, DateOnly Klaar, bool TeLaat) Datums(Producttype t, int aantal, DateOnly? uiterlijk)
    {
        var dagen = t.Doorlooptijd(aantal);
        if (uiterlijk is DateOnly u)
        {
            var start = WerkdagenTerug(u, dagen);
            if (start >= Vandaag) return (start, u, false);
            return (WerkdagenVooruit(Vandaag, 0), WerkdagenVooruit(Vandaag, dagen), true);
        }
        var s = WerkdagenVooruit(Vandaag, 0);
        return (s, WerkdagenVooruit(s, dagen), false);
    }

    // ================================================================ productieorders

    public class Productieorder
    {
        public int Id { get; init; }
        public string Nummer { get; init; } = "";
        public int TypeId { get; init; }
        public string Type { get; init; } = "";
        public int Aantal { get; init; }
        public DateOnly? StartOp { get; set; }
        public DateOnly? KlaarOp { get; set; }
        public string Status { get; set; } = Gepland;
        public int? OuderId { get; init; }
        public int? PlanbordRijId { get; init; }
        public string Opmerking { get; init; } = "";
        public string Voor { get; set; } = "voorraad";
        /// <summary>Exemplaren per status, bv. "2 In productie, 1 Product gereed".</summary>
        public string Voortgang { get; set; } = "";
        public int Exemplaren { get; set; }
    }

    /// <summary>Lopende productieorders (en die van de laatste 30 dagen klaar of vervallen); neemt eerst geschoven balken over en zet klaar wat klaar is.</summary>
    public async Task<List<Productieorder>> OrdersAsync()
    {
        var lijst = new List<Productieorder>();
        if (!await AanwezigAsync()) return lijst;
        await NeemPlanbordOverAsync();
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductieorderID`, p.`Nummer`, p.`ProductNameID`, COALESCE(n.`ProductName`, ''), p.`Aantal`, p.`StartOp`, p.`KlaarOp`, " +
            "       p.`Status`, p.`OuderID`, p.`PlanbordRijID`, COALESCE(p.`Opmerking`, '') " +
            "  FROM `Productieorders` p LEFT JOIN `ProductNames` n ON n.`ProductNameID` = p.`ProductNameID` " +
            " WHERE p.`Status` IN ('gepland', 'gestart') OR p.`AangemaaktOp` >= NOW() - INTERVAL 30 DAY OR p.`KlaarOp` >= CURDATE() - INTERVAL 30 DAY " +
            " ORDER BY p.`StartOp`, p.`ProductieorderID`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
                lijst.Add(new Productieorder
                {
                    Id = r.GetInt32(0), Nummer = S(r, 1), TypeId = r.GetInt32(2), Type = S(r, 3), Aantal = r.GetInt32(4), StartOp = DT(r, 5),
                    KlaarOp = DT(r, 6), Status = S(r, 7), OuderId = IN(r, 8), PlanbordRijId = IN(r, 9), Opmerking = S(r, 10),
                });
        if (lijst.Count == 0) return lijst;
        var ids = string.Join(",", lijst.Select(o => o.Id));
        var perId = lijst.ToDictionary(o => o.Id);

        await using (var cmd = new MySqlCommand(
            "SELECT pr.`ProductieorderID`, GROUP_CONCAT(CONCAT(pr.`Aantal`, '× ', o.`Ordernummer`) ORDER BY o.`Ordernummer` SEPARATOR ', ') " +
            "  FROM `ProductieorderRegels` pr JOIN `VerkoopOrderRegels` g ON g.`RegelID` = pr.`VerkoopOrderRegelID` " +
            "  JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID` " +
            $" WHERE pr.`ProductieorderID` IN ({ids}) GROUP BY pr.`ProductieorderID`", cn))
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) perId[r.GetInt32(0)].Voor = S(r, 1);
        foreach (var o in lijst.Where(o => o.OuderId is int ou && perId.ContainsKey(ou)))
            o.Voor = "voor " + perId[o.OuderId!.Value].Nummer;

        var klaarIds = new List<int>();
        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductieorderID`, COALESCE(s.`Status`, '?'), UPPER(COALESCE(s.`StatusShort`, '')), COUNT(*) FROM `Producten` p " +
            "  LEFT JOIN `ProductStatus` s ON s.`ProductStatusID` = p.`ProductStatusID` " +
            $" WHERE p.`ProductieorderID` IN ({ids}) AND COALESCE(p.`isDeleted`, 0) = 0 GROUP BY p.`ProductieorderID`, s.`Status`, s.`StatusShort`", cn))
        {
            var perOrder = new Dictionary<int, List<(string Status, string Kort, int N)>>();
            await using (var r = await cmd.ExecuteReaderAsync())
                while (await r.ReadAsync())
                {
                    if (!perOrder.TryGetValue(r.GetInt32(0), out var l)) perOrder[r.GetInt32(0)] = l = new();
                    l.Add((S(r, 1), S(r, 2), Convert.ToInt32(r.GetValue(3))));
                }
            foreach (var (id, l) in perOrder)
            {
                var o = perId[id];
                o.Exemplaren = l.Sum(x => x.N);
                o.Voortgang = string.Join(", ", l.Select(x => $"{x.N} {x.Status}"));
                var klaar = l.Where(x => x.Kort is "OK" or "GELEVERD").Sum(x => x.N);
                if (o.Status == Gestart && klaar >= o.Aantal) { o.Status = Klaar; klaarIds.Add(id); }
            }
        }
        if (klaarIds.Count > 0)
        {
            await using var upd = new MySqlCommand($"UPDATE `Productieorders` SET `Status` = 'klaar' WHERE `ProductieorderID` IN ({string.Join(",", klaarIds)})", cn);
            await upd.ExecuteNonQueryAsync();
        }
        return lijst;
    }

    /// <summary>Per verkooporderregel de productieorder(s) die hem dekken, bv. "PR-2027-003 klaar 14-02" (voor Te leveren).</summary>
    public async Task<Dictionary<int, string>> DekkingAsync()
    {
        var uit = new Dictionary<int, string>();
        if (!await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT pr.`VerkoopOrderRegelID`, p.`Nummer`, p.`Status`, p.`KlaarOp` FROM `ProductieorderRegels` pr " +
            "  JOIN `Productieorders` p ON p.`ProductieorderID` = pr.`ProductieorderID` WHERE p.`Status` <> 'vervallen' ORDER BY p.`KlaarOp`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var tekst = $"{S(r, 1)} {(S(r, 2) == Klaar ? "klaar" : DT(r, 3) is DateOnly d ? "klaar " + d.ToString("dd-MM") : S(r, 2))}";
            uit[r.GetInt32(0)] = uit.TryGetValue(r.GetInt32(0), out var al) ? al + ", " + tekst : tekst;
        }
        return uit;
    }

    private async Task<string> VolgendNummerAsync(MySqlConnection cn)
    {
        var jaar = DateTime.Today.Year;
        await using var cmd = new MySqlCommand("SELECT MAX(CAST(SUBSTRING(`Nummer`, 9) AS UNSIGNED)) FROM `Productieorders` WHERE `Nummer` LIKE @pre", cn);
        cmd.Parameters.AddWithValue("@pre", $"PR-{jaar}-%");
        var v = await cmd.ExecuteScalarAsync();
        return $"PR-{jaar}-{(v is null or DBNull ? 1 : Convert.ToInt32(v) + 1):000}";
    }

    /// <summary>
    /// Een productieorder maken uit een voorstel, met de halffabricaten eronder (voor wat niet op voorraad is boven de gewenste
    /// voorraad), en alles op het planbord. Geeft het aantal gemaakte productieorders.
    /// </summary>
    public async Task<int> MaakAsync(Voorstel v, int? door)
    {
        var typen = await TypenAsync();
        if (!typen.TryGetValue(v.TypeId, out var t)) throw new InvalidOperationException("Dit producttype bestaat niet meer.");
        var groep = await PlanbordGroepAsync();
        var n = 0;
        // vrije halffabricaten boven de gewenste voorraad mogen opgebruikt worden; binnen deze ronde worden ze afgeboekt
        var overschot = typen.Values.ToDictionary(x => x.Id, x => Math.Max(0, x.Vrij + x.LopendVoorraad - (x.GewensteVoorraad ?? 0)));
        await MaakEenAsync(t, v.Aantal, v.Start, v.Klaar, v.Regels, null, groep, typen, overschot, 0, door, () => n++);
        return n;
    }

    private async Task MaakEenAsync(Producttype t, int aantal, DateOnly start, DateOnly klaar, IReadOnlyList<(int RegelId, int Aantal)> regels,
                                    int? ouderId, int? planbordOuder, Dictionary<int, Producttype> typen, Dictionary<int, int> overschot,
                                    int niveau, int? door, Action geteld)
    {
        int id; string nummer;
        await using (var cn = await OpenAsync())
        {
            var bv = await BvAsync(cn);
            for (var poging = 0; ; poging++)
            {
                nummer = await VolgendNummerAsync(cn);
                try
                {
                    await using var cmd = new MySqlCommand(
                        "INSERT INTO `Productieorders` (`Nummer`, `ProductNameID`, `BvID`, `Aantal`, `StartOp`, `KlaarOp`, `Status`, `OuderID`, `AangemaaktOp`, `AangemaaktDoor`) " +
                        "VALUES (@nr, @t, @bv, @n, @s, @k, 'gepland', @o, NOW(), @d); SELECT LAST_INSERT_ID();", cn);
                    cmd.Parameters.AddWithValue("@nr", nummer);
                    cmd.Parameters.AddWithValue("@t", t.Id);
                    cmd.Parameters.AddWithValue("@bv", (object?)bv ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@n", aantal);
                    cmd.Parameters.AddWithValue("@s", D(start));
                    cmd.Parameters.AddWithValue("@k", D(klaar));
                    cmd.Parameters.AddWithValue("@o", (object?)ouderId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                    id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                    break;
                }
                catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry && poging < 3) { }
            }
            foreach (var (regel, n) in regels)
            {
                await using var cmd = new MySqlCommand(
                    "INSERT INTO `ProductieorderRegels` (`ProductieorderID`, `VerkoopOrderRegelID`, `Aantal`) VALUES (@p, @r, @n)", cn);
                cmd.Parameters.AddWithValue("@p", id);
                cmd.Parameters.AddWithValue("@r", regel);
                cmd.Parameters.AddWithValue("@n", n);
                await cmd.ExecuteNonQueryAsync();
            }
        }
        geteld();

        // planbord: een rij met een balk van start tot klaar (onder de groep, of onder de rij van de ouder)
        int? rij = null;
        try
        {
            if (planbordOuder is int po)
            {
                rij = await _planbord.NieuweRijAsync(po, null, Kort($"{nummer} {t.Naam} × {aantal}", 200), "MPR");
                await _planbord.BewaarItemAsync(new PlanItem(0, rij.Value, false, start.ToDateTime(new TimeOnly(8, 0)), klaar.ToDateTime(new TimeOnly(17, 0)),
                                                             "To Do", "", nummer, ouderId is null ? "" : "halffabricaat"));
                await using var cn = await OpenAsync();
                await using var cmd = new MySqlCommand("UPDATE `Productieorders` SET `PlanbordRijID` = @r WHERE `ProductieorderID` = @p", cn);
                cmd.Parameters.AddWithValue("@r", rij.Value);
                cmd.Parameters.AddWithValue("@p", id);
                await cmd.ExecuteNonQueryAsync();
            }
        }
        catch (Exception ex) { _log.LogWarning(ex, "Productieorder {Nr} niet op het planbord gezet", nummer); }

        // halffabricaten: per onderdeel van de stuklijst wat niet uit het overschot komt
        if (niveau >= MaxNiveaus - 1) return;
        foreach (var (onderdeel, perStuk) in t.Stuklijst)
        {
            if (!typen.TryGetValue(onderdeel, out var ot)) continue;
            var nodig = perStuk * aantal;
            var uitVoorraad = Math.Min(nodig, overschot.GetValueOrDefault(onderdeel));
            overschot[onderdeel] = overschot.GetValueOrDefault(onderdeel) - uitVoorraad;
            var bouw = nodig - uitVoorraad;
            if (bouw <= 0) continue;
            var kKlaar = WerkdagenTerug(start, 1);
            var kStart = WerkdagenTerug(kKlaar, ot.Doorlooptijd(bouw));
            if (kStart < Vandaag) { kStart = WerkdagenVooruit(Vandaag, 0); kKlaar = WerkdagenVooruit(kStart, ot.Doorlooptijd(bouw)); }
            await MaakEenAsync(ot, bouw, kStart, kKlaar, Array.Empty<(int, int)>(), id, rij ?? planbordOuder, typen, overschot, niveau + 1, door, geteld);
        }
    }

    private static string Kort(string s, int max) => s.Length > max ? s[..max] : s;

    /// <summary>De groep "Productie MPR" bovenaan het planbord (aangemaakt als hij er nog niet is); null als het planbord er niet is.</summary>
    private async Task<int?> PlanbordGroepAsync()
    {
        try
        {
            if (!await _planbord.AanwezigAsync()) return null;
            var (rijen, _) = await _planbord.AllesAsync();
            if (rijen.FirstOrDefault(r => r.OuderId is null && r.Naam.Trim().Equals(PlanbordGroep, StringComparison.OrdinalIgnoreCase)) is { } g) return g.Id;
            return await _planbord.NieuweRijAsync(null, null, PlanbordGroep, "MPR");
        }
        catch (Exception ex) { _log.LogWarning(ex, "Planbordgroep {G} niet gevonden of gemaakt", PlanbordGroep); return null; }
    }

    /// <summary>Geschoven balken op het planbord overnemen als start- en klaardatum (gepland en gestart).</summary>
    private async Task NeemPlanbordOverAsync()
    {
        try
        {
            if (!await _planbord.AanwezigAsync()) return;
            var (_, items) = await _planbord.AllesAsync();
            var perRij = items.Where(i => !i.Symbool).GroupBy(i => i.RijId).ToDictionary(g => g.Key, g => g.OrderBy(i => i.Start).First());
            await using var cn = await OpenAsync();
            var wijzig = new List<(int Id, DateOnly Start, DateOnly Klaar)>();
            await using (var cmd = new MySqlCommand(
                "SELECT `ProductieorderID`, `PlanbordRijID`, `StartOp`, `KlaarOp` FROM `Productieorders` WHERE `Status` IN ('gepland', 'gestart') AND `PlanbordRijID` IS NOT NULL", cn))
            await using (var r = await cmd.ExecuteReaderAsync())
                while (await r.ReadAsync())
                    if (perRij.TryGetValue(r.GetInt32(1), out var it))
                    {
                        var s = DateOnly.FromDateTime(it.Start);
                        var k = DateOnly.FromDateTime(it.Einde ?? it.Start);
                        if (s != DT(r, 2) || k != DT(r, 3)) wijzig.Add((r.GetInt32(0), s, k));
                    }
            foreach (var (id, s, k) in wijzig)
            {
                await using var upd = new MySqlCommand("UPDATE `Productieorders` SET `StartOp` = @s, `KlaarOp` = @k WHERE `ProductieorderID` = @id", cn);
                upd.Parameters.AddWithValue("@s", D(s));
                upd.Parameters.AddWithValue("@k", D(k));
                upd.Parameters.AddWithValue("@id", id);
                await upd.ExecuteNonQueryAsync();
            }
        }
        catch (Exception ex) { _log.LogWarning(ex, "Planbord niet overgenomen in de productieplanning"); }
    }

    /// <summary>
    /// Starten: de exemplaren aanmaken (serienummers zoals altijd), status In productie, de productieorder erbij. Een
    /// exemplaar voor een orderregel krijgt de klant van die order; voor de voorraad blijft de klant leeg.
    /// </summary>
    public async Task<string> StartAsync(int productieorderId, int? door)
    {
        int type, aantal; string status, nummer;
        var klanten = new List<int>();
        await using (var cn = await OpenAsync())
        {
            await using (var cmd = new MySqlCommand("SELECT `ProductNameID`, `Aantal`, `Status`, `Nummer` FROM `Productieorders` WHERE `ProductieorderID` = @p", cn))
            {
                cmd.Parameters.AddWithValue("@p", productieorderId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync()) throw new InvalidOperationException("Deze productieorder bestaat niet meer.");
                type = r.GetInt32(0); aantal = r.GetInt32(1); status = S(r, 2); nummer = S(r, 3);
            }
            if (status != Gepland) throw new InvalidOperationException($"{nummer} staat op {status}; alleen een geplande order kan starten.");
            await using (var cmd = new MySqlCommand(
                "SELECT o.`KlantID`, pr.`Aantal` FROM `ProductieorderRegels` pr JOIN `VerkoopOrderRegels` g ON g.`RegelID` = pr.`VerkoopOrderRegelID` " +
                "  JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID` WHERE pr.`ProductieorderID` = @p", cn))
            {
                cmd.Parameters.AddWithValue("@p", productieorderId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) for (var i = 0; i < Convert.ToInt32(r.GetValue(1)); i++) klanten.Add(r.GetInt32(0));
            }
        }

        var ids = await _producten.NieuweProductenAsync(type, aantal, null, null, door);
        var inProductie = (await _producten.GetStatusIdsMetNaamAsync("PROD")).DefaultIfEmpty().Min();
        // rechtstreeks (niet via UpdateVeldAsync: die onthoudt de kolommen van Producten tot de app herstart)
        await using (var cn = await OpenAsync())
            for (var i = 0; i < ids.Count; i++)
            {
                await using var upd = new MySqlCommand(
                    "UPDATE `Producten` SET `KlantID` = @k, `ProductieorderID` = @p" + (inProductie > 0 ? ", `ProductStatusID` = @s" : "") +
                    " WHERE `ProductenID` = @id", cn);
                upd.Parameters.AddWithValue("@k", i < klanten.Count ? klanten[i] : DBNull.Value);
                upd.Parameters.AddWithValue("@p", productieorderId);
                upd.Parameters.AddWithValue("@s", inProductie);
                upd.Parameters.AddWithValue("@id", ids[i]);
                await upd.ExecuteNonQueryAsync();
            }
        for (var i = 0; i < ids.Count; i++)
        {
            try { await _producten.VoegHistorieToeAsync(ids[i], $"Aangemaakt met productieorder {nummer}", ProductVelden.HistorieLevensloop, door); } catch { }
        }
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "UPDATE `Productieorders` SET `Status` = 'gestart', `GestartOp` = NOW(), `GestartDoor` = @d WHERE `ProductieorderID` = @p", cn))
        {
            cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@p", productieorderId);
            await cmd.ExecuteNonQueryAsync();
        }
        return $"{nummer} is gestart: {ids.Count} exemplaar{(ids.Count == 1 ? "" : "en")} aangemaakt.";
    }

    /// <summary>Een geplande productieorder (en zijn geplande halffabricaten) laten vervallen; de rijen gaan van het planbord.</summary>
    public async Task<string> VervalAsync(int productieorderId)
    {
        var weg = new List<(int Id, int? Rij, string Nummer)>();
        await using var cn = await OpenAsync();
        var rij = new Queue<int>(); rij.Enqueue(productieorderId);
        while (rij.Count > 0)
        {
            var id = rij.Dequeue();
            await using (var cmd = new MySqlCommand("SELECT `Status`, `PlanbordRijID`, `Nummer` FROM `Productieorders` WHERE `ProductieorderID` = @p", cn))
            {
                cmd.Parameters.AddWithValue("@p", id);
                await using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync()) continue;
                if (S(r, 0) != Gepland)
                {
                    if (id == productieorderId) throw new InvalidOperationException($"{S(r, 2)} staat op {S(r, 0)}; alleen een geplande order kan vervallen.");
                    continue;
                }
                weg.Add((id, IN(r, 1), S(r, 2)));
            }
            await using (var cmd = new MySqlCommand("SELECT `ProductieorderID` FROM `Productieorders` WHERE `OuderID` = @p", cn))
            {
                cmd.Parameters.AddWithValue("@p", id);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) rij.Enqueue(r.GetInt32(0));
            }
        }
        foreach (var (id, _, _) in weg)
        {
            await using var upd = new MySqlCommand("UPDATE `Productieorders` SET `Status` = 'vervallen', `PlanbordRijID` = NULL WHERE `ProductieorderID` = @p", cn);
            upd.Parameters.AddWithValue("@p", id);
            await upd.ExecuteNonQueryAsync();
        }
        foreach (var (_, r, _) in weg.AsEnumerable().Reverse())
            if (r is int rr) try { await _planbord.VerwijderRijAsync(rr); } catch { }
        return weg.Count == 1 ? $"{weg[0].Nummer} is vervallen." : $"{weg[0].Nummer} en {weg.Count - 1} halffabricaatorder(s) zijn vervallen.";
    }
}
