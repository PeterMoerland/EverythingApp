using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Een regel van de materiaallijst van een werkorder: zoveel van dit artikel is nodig. <paramref name="PrijsVast"/> is de
/// bevroren inkoopprijs per stuk (leeg zolang de lijst niet bevroren is), <paramref name="PrijsNu"/> de prijs van het
/// artikel op dit moment.
/// </summary>
public record MateriaalLijstRegel(int Id, int ArtikelId, string Code, string Omschrijving, string CodeFabrikant, double Aantal,
                             string Bron, string Herkomst, string Opmerking, decimal? PrijsVast, DateTime? PrijsOp,
                             decimal? PrijsNu, string Leverancier);

/// <summary>Wat er van een artikel op deze werkorder al loopt, in stuks.</summary>
/// <param name="Aangevraagd">In de orderbatch, of op een bestelling die nog niet besteld is (status 0-3).</param>
/// <param name="Besteld">Op een bestelling die besteld of gereed is (status 4-6).</param>
/// <param name="Binnen">Daarvan ontvangen (OrderItemsDelivered).</param>
/// <param name="UitVoorraad">Uit de voorraad uitgegeven op deze werkorder (ProjectMaterialsDelivered).</param>
public record MateriaalStand(double Aangevraagd, double Besteld, double Binnen, double UitVoorraad)
{
    public static readonly MateriaalStand Niets = new(0, 0, 0, 0);
    /// <summary>Alles wat de behoefte al dekt of gaat dekken.</summary>
    public double Geregeld => Aangevraagd + Besteld + UitVoorraad;
}

/// <summary>Wat er van een artikel op deze werkorder op bestellingen staat, in geld (stap 5, kostenoverzicht).</summary>
/// <param name="Bedrag">Het regeltotaal van de orderregels met een prijs.</param>
/// <param name="AantalMetPrijs">Het aantal op die regels; de rest van wat aangevraagd of besteld is heeft nog geen prijs.</param>
public record MateriaalBedrag(decimal Bedrag, double AantalMetPrijs)
{
    public static readonly MateriaalBedrag Niets = new(0, 0);
}

/// <summary>De kosten van een artikel op een werkorder: begroot tegenover wat het wordt.</summary>
/// <param name="Orders">Op bestellingen (regels zonder prijs en de orderbatch geschat tegen de prijs van de lijst).</param>
/// <param name="Voorraad">Uit voorraad uitgegeven of gereserveerd, tegen de prijs van de lijst.</param>
/// <param name="Open">Nog te bestellen: het tekort tegen de prijs van de lijst.</param>
/// <param name="Schatting">In <paramref name="Orders"/> zit een geschat deel.</param>
public record MateriaalKosten(decimal Begroot, decimal Orders, decimal Voorraad, decimal Open, bool Schatting)
{
    public static readonly MateriaalKosten Niets = new(0, 0, 0, 0, false);
    public decimal Verwacht => Orders + Voorraad + Open;
    public decimal Verschil => Verwacht - Begroot;

    public static MateriaalKosten operator +(MateriaalKosten a, MateriaalKosten b)
        => new(a.Begroot + b.Begroot, a.Orders + b.Orders, a.Voorraad + b.Voorraad, a.Open + b.Open, a.Schatting || b.Schatting);

    /// <summary>
    /// De kosten van een artikel. <paramref name="stand"/> en <paramref name="bedrag"/> zijn die van na de verdeling van
    /// samen bestelde regels; <paramref name="prijs"/> is de prijs per stuk van de lijst (bevroren als die er is).
    /// </summary>
    public static MateriaalKosten Reken(double nodig, decimal begroot, decimal? prijs, MateriaalStand stand, MateriaalBedrag bedrag, double gereserveerd)
    {
        var p = prijs ?? 0;
        var zonderPrijs = Math.Max(0, stand.Aangevraagd + stand.Besteld - bedrag.AantalMetPrijs);
        return new(begroot, bedrag.Bedrag + (decimal)zonderPrijs * p, (decimal)(stand.UitVoorraad + gereserveerd) * p,
                   (decimal)Math.Max(0, nodig - stand.Geregeld - gereserveerd) * p, zonderPrijs > 0.0005);
    }

    /// <summary>De kosten per artikel van een lijst, en apart wat wel besteld of uitgegeven is maar niet op de lijst staat.</summary>
    public static (Dictionary<int, MateriaalKosten> PerArtikel, MateriaalKosten Buiten) VanLijst(
        MateriaalLijst lijst, IReadOnlyDictionary<int, MateriaalBedrag> bedragen, Func<int, double> gereserveerd)
    {
        var per = new Dictionary<int, MateriaalKosten>();
        foreach (var g in lijst.Regels.GroupBy(r => r.ArtikelId))
        {
            var nodig = g.Sum(x => x.Aantal);
            var begroot = g.Sum(x => (lijst.Prijs(x) ?? 0) * (decimal)x.Aantal);
            decimal? prijs = nodig > 0 && g.Any(x => lijst.Prijs(x) is not null) ? begroot / (decimal)nodig : lijst.Prijs(g.First());
            per[g.Key] = Reken(nodig, begroot, prijs, lijst.StandVan(g.Key), bedragen.GetValueOrDefault(g.Key, MateriaalBedrag.Niets), gereserveerd(g.Key));
        }
        var buiten = lijst.NietOpLijst.Aggregate(Niets, (t, a) =>
            t + Reken(0, 0, a.Prijs, lijst.StandVan(a.Id), bedragen.GetValueOrDefault(a.Id, MateriaalBedrag.Niets), 0));
        return (per, buiten);
    }
}

/// <summary>Een artikel met zijn prijs van nu, voor de lijst.</summary>
public record MateriaalArtikel(int Id, string Code, string Omschrijving, string CodeFabrikant, decimal? Prijs, string Leverancier);

/// <summary>De materiaallijst van een werkorder met de stand per artikel.</summary>
public class MateriaalLijst
{
    public int WerkorderId { get; init; }
    /// <summary>Leeg = de prijzen lopen mee met de artikelprijs.</summary>
    public DateTime? BevrorenOp { get; init; }
    public string BevrorenDoor { get; init; } = "";
    public List<MateriaalLijstRegel> Regels { get; init; } = new();
    /// <summary>Per artikel wat er aangevraagd, besteld, binnen en uit voorraad gehaald is; ook artikelen die niet op de lijst staan.</summary>
    public Dictionary<int, MateriaalStand> Stand { get; init; } = new();
    /// <summary>De artikelen uit <see cref="Stand"/> die niet op de lijst staan.</summary>
    public List<MateriaalArtikel> NietOpLijst { get; init; } = new();

    public MateriaalStand StandVan(int artikelId) => Stand.GetValueOrDefault(artikelId, MateriaalStand.Niets);

    /// <summary>De prijs die voor de regel telt: bevroren als die er is, anders die van nu.</summary>
    public decimal? Prijs(MateriaalLijstRegel r) => BevrorenOp is not null && r.PrijsVast is not null ? r.PrijsVast : r.PrijsNu;

    /// <summary>De regel is na het bevriezen toegevoegd (prijs van een latere dag).</summary>
    public bool NaBevriezen(MateriaalLijstRegel r) => BevrorenOp is DateTime b && r.PrijsOp is DateTime p && p > b.AddSeconds(5);
}

/// <summary>
/// Materiaallijst per werkorder (Projecten ▸ werkorder ▸ tab Materiaal; stap 1 van projectmaterialen, overleg Peter
/// 5-12-2026). Tabellen uit Materiaallijst_MariaDB.sql; zolang dat script niet gedraaid is geeft <see cref="LeesAsync"/> null.
/// De lijst is de behoefte; besteld en binnen worden gelezen uit de bestellingen op dezelfde werkorder.
/// </summary>
public interface IMateriaalLijstRepository
{
    bool Beschikbaar { get; }
    /// <summary>De lijst staat alleen in het geheugen (lokaal testen): het scherm schrijft dan ook niet in de orderbatch.</summary>
    bool AlleenGeheugen { get; }
    /// <summary>null = de tabellen bestaan nog niet.</summary>
    Task<MateriaalLijst?> LeesAsync(int werkorderId);
    /// <summary>Handmatig een artikel erbij; staat het er al als handmatige regel, dan wordt het aantal opgehoogd.</summary>
    Task VoegToeAsync(int werkorderId, int artikelId, double aantal, string opmerking, int? door);
    Task ZetAantalAsync(int regelId, double aantal, int? door);
    Task ZetOpmerkingAsync(int regelId, string opmerking, int? door);
    Task VerwijderAsync(int regelId);
    /// <summary>De prijzen vastleggen op de artikelprijs van nu; een lijst die al bevroren is blijft zoals hij is. Geeft het aantal bevroren lijsten.</summary>
    Task<int> BevriesAsync(IReadOnlyCollection<int> werkorderIds, int? door);
    /// <summary>De bevriezing weghalen: de prijzen lopen weer mee.</summary>
    Task HefBevriezingOpAsync(int werkorderId);
    /// <summary>Per artikel het bedrag van de orderregels op deze werkorder (alleen lezen; stap 5, kostenoverzicht).</summary>
    Task<Dictionary<int, MateriaalBedrag>> BedragenAsync(int werkorderId);
}

public class GeenMateriaalLijstRepository : IMateriaalLijstRepository
{
    public bool Beschikbaar => false;
    public bool AlleenGeheugen => false;
    public Task<MateriaalLijst?> LeesAsync(int werkorderId) => Task.FromResult<MateriaalLijst?>(null);
    public Task VoegToeAsync(int werkorderId, int artikelId, double aantal, string opmerking, int? door) => throw new InvalidOperationException("Er is geen database.");
    public Task ZetAantalAsync(int regelId, double aantal, int? door) => Task.CompletedTask;
    public Task ZetOpmerkingAsync(int regelId, string opmerking, int? door) => Task.CompletedTask;
    public Task VerwijderAsync(int regelId) => Task.CompletedTask;
    public Task<int> BevriesAsync(IReadOnlyCollection<int> werkorderIds, int? door) => Task.FromResult(0);
    public Task HefBevriezingOpAsync(int werkorderId) => Task.CompletedTask;
    public Task<Dictionary<int, MateriaalBedrag>> BedragenAsync(int werkorderId) => Task.FromResult(new Dictionary<int, MateriaalBedrag>());
}

/// <summary>
/// Lokaal testen zonder te schrijven (Materiaal__Geheugen=true): de lijst en de bevriezing staan alleen in het geheugen;
/// artikelen, prijzen en de stand van de bestellingen worden echt gelezen.
/// </summary>
public class GeheugenMateriaalLijstRepository : IMateriaalLijstRepository
{
    private sealed class Rij
    {
        public int Id, WerkorderId, ArtikelId, ImportId;
        public double Aantal;
        public string Opmerking = "", Bron = "MAN", Herkomst = "";
        public decimal? Prijs;
        public DateTime? PrijsOp;
    }

    private readonly MySqlMateriaalLijstRepository _echt;
    private readonly List<Rij> _rijen = new();
    private readonly Dictionary<int, DateTime> _bevroren = new();
    private int _volgend = 1;

    public GeheugenMateriaalLijstRepository(MySqlMateriaalLijstRepository echt) => _echt = echt;

    public bool Beschikbaar => true;
    public bool AlleenGeheugen => true;
    public Task<Dictionary<int, MateriaalBedrag>> BedragenAsync(int werkorderId) => _echt.BedragenAsync(werkorderId);

    public async Task<MateriaalLijst?> LeesAsync(int werkorderId)
    {
        List<Rij> rijen; DateTime? bevroren;
        lock (_rijen)
        {
            rijen = _rijen.Where(r => r.WerkorderId == werkorderId).Select(r => new Rij
            { Id = r.Id, WerkorderId = r.WerkorderId, ArtikelId = r.ArtikelId, Aantal = r.Aantal, Opmerking = r.Opmerking, Prijs = r.Prijs, PrijsOp = r.PrijsOp,
              Bron = r.Bron, Herkomst = r.Herkomst }).ToList();
            bevroren = _bevroren.TryGetValue(werkorderId, out var b) ? b : null;
        }
        var stand = await _echt.StandAsync(werkorderId);
        var artikelen = await _echt.ArtikelenAsync(rijen.Select(r => r.ArtikelId).Concat(stand.Keys));
        return MySqlMateriaalLijstRepository.Bouw(werkorderId, bevroren, bevroren is null ? "" : "jou (proef)",
            rijen.Select(r => (r.Id, r.ArtikelId, r.Aantal, r.Bron, r.Herkomst, r.Opmerking, r.Prijs, r.PrijsOp)), stand, artikelen);
    }

    /// <summary>
    /// De regels van een goedgekeurde import op de lijst zetten en die van de vorige versies weghalen (voor de
    /// geheugen-import). Op een bevroren lijst houdt een artikel dat er al stond zijn prijs; een nieuw artikel krijgt die van nu.
    /// </summary>
    public async Task VervangImportAsync(int werkorderId, int importId, string bron, IReadOnlyCollection<int> vorige,
                                         IReadOnlyList<(int ArtikelId, double Aantal, string Herkomst)> regels)
    {
        var artikelen = await _echt.ArtikelenAsync(regels.Select(r => r.ArtikelId));
        lock (_rijen)
        {
            var oud = _rijen.Where(r => r.ImportId != 0 && vorige.Contains(r.ImportId) && r.PrijsOp is not null)
                            .GroupBy(r => r.ArtikelId).ToDictionary(g => g.Key, g => (g.First().Prijs, g.First().PrijsOp));
            _rijen.RemoveAll(r => r.ImportId != 0 && vorige.Contains(r.ImportId));
            var vast = _bevroren.ContainsKey(werkorderId);
            foreach (var (artikel, aantal, herkomst) in regels)
            {
                var houdt = oud.TryGetValue(artikel, out var o);
                _rijen.Add(new Rij { Id = _volgend++, WerkorderId = werkorderId, ArtikelId = artikel, Aantal = aantal, Bron = bron, Herkomst = herkomst, ImportId = importId,
                                     Prijs = houdt ? o.Prijs : vast ? artikelen.GetValueOrDefault(artikel)?.Prijs : null,
                                     PrijsOp = houdt ? o.PrijsOp : vast ? DateTime.Now : null });
            }
        }
    }

    public async Task VoegToeAsync(int werkorderId, int artikelId, double aantal, string opmerking, int? door)
    {
        if (aantal <= 0) throw new InvalidOperationException("Geen juist aantal ingevoerd.");
        var prijs = (await _echt.ArtikelenAsync(new[] { artikelId })).GetValueOrDefault(artikelId)?.Prijs;
        lock (_rijen)
        {
            var al = _rijen.FirstOrDefault(r => r.WerkorderId == werkorderId && r.ArtikelId == artikelId && r.Bron == "MAN");
            if (al is not null) { al.Aantal += aantal; return; }
            var vast = _bevroren.ContainsKey(werkorderId);
            _rijen.Add(new Rij { Id = _volgend++, WerkorderId = werkorderId, ArtikelId = artikelId, Aantal = aantal, Opmerking = opmerking.Trim(),
                                 Prijs = vast ? prijs : null, PrijsOp = vast ? DateTime.Now : null });
        }
    }

    public Task ZetAantalAsync(int regelId, double aantal, int? door)
    {
        if (aantal <= 0) throw new InvalidOperationException("Geen juist aantal ingevoerd.");
        lock (_rijen) { if (_rijen.FirstOrDefault(r => r.Id == regelId) is { } r) r.Aantal = aantal; }
        return Task.CompletedTask;
    }

    public Task ZetOpmerkingAsync(int regelId, string opmerking, int? door)
    {
        lock (_rijen) { if (_rijen.FirstOrDefault(r => r.Id == regelId) is { } r) r.Opmerking = opmerking.Trim(); }
        return Task.CompletedTask;
    }

    public Task VerwijderAsync(int regelId)
    {
        lock (_rijen) _rijen.RemoveAll(r => r.Id == regelId && r.Bron == "MAN");
        return Task.CompletedTask;
    }

    public async Task<int> BevriesAsync(IReadOnlyCollection<int> werkorderIds, int? door)
    {
        List<int> ids;
        lock (_rijen) ids = _rijen.Where(r => werkorderIds.Contains(r.WerkorderId)).Select(r => r.ArtikelId).Distinct().ToList();
        var artikelen = await _echt.ArtikelenAsync(ids);
        var n = 0;
        lock (_rijen)
            foreach (var w in werkorderIds.Where(w => !_bevroren.ContainsKey(w)))
            {
                var nu = DateTime.Now;
                _bevroren[w] = nu; n++;
                foreach (var r in _rijen.Where(r => r.WerkorderId == w && r.Prijs is null))
                { r.Prijs = artikelen.GetValueOrDefault(r.ArtikelId)?.Prijs; r.PrijsOp = nu; }
            }
        return n;
    }

    public Task HefBevriezingOpAsync(int werkorderId)
    {
        lock (_rijen)
        {
            _bevroren.Remove(werkorderId);
            foreach (var r in _rijen.Where(r => r.WerkorderId == werkorderId)) { r.Prijs = null; r.PrijsOp = null; }
        }
        return Task.CompletedTask;
    }
}

public class MySqlMateriaalLijstRepository : IMateriaalLijstRepository
{
    private readonly string _cs;
    private bool _tabellen;
    public MySqlMateriaalLijstRepository(string connectionString) => _cs = connectionString;
    public bool Beschikbaar => true;
    public bool AlleenGeheugen => false;

    private const string Script = "De materiaallijst kan pas na Materiaallijst_MariaDB.sql.";

    /// <summary>
    /// De inkoopprijs per stuk van artikel <c>a</c> op dit moment: de voorkeursleverancier (anders de duurste, zoals de
    /// offerte rekent) als prijs per verpakking × (1 − korting) / stuks per verpakking; zonder leverancier de vastgestelde
    /// of de geschatte kostprijs van het artikel (maakdelen).
    /// </summary>
    private const string Inkoop = "COALESCE(s.`PrijsPerVE`, 0) * (1 - COALESCE(s.`Korting`, 0)) / IF(COALESCE(s.`StuksPerVE`, 0) = 0, 1, s.`StuksPerVE`)";
    private const string Voorkeur = " ORDER BY (COALESCE(s.`PreferedSupplier`, 0) <> 0) DESC, " + Inkoop + " DESC LIMIT 1";
    internal const string PrijsNu =
        "COALESCE((SELECT TRUNCATE(" + Inkoop + ", 3) FROM `ArtikelSupplier` s WHERE s.`ArtikelID` = a.`ArtikelID`" + Voorkeur + "), " +
        "         NULLIF(a.`VastgesteldeKostprijs`, 0), NULLIF(a.`SchattingsKostprijsStuk`, 0))";

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private async Task<bool> TabellenAsync(MySqlConnection cn)
    {
        if (_tabellen) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('MateriaalLijst', 'MateriaalRegel')", cn);
        _tabellen = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
        return _tabellen;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();
    private static double D(MySqlDataReader r, int i) => r.IsDBNull(i) ? 0 : Convert.ToDouble(r.GetValue(i));
    private static decimal? M(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToDecimal(r.GetValue(i));

    /// <summary>Artikelen met hun prijs van nu. Alleen lezen.</summary>
    public async Task<Dictionary<int, MateriaalArtikel>> ArtikelenAsync(IEnumerable<int> artikelIds)
    {
        var ids = artikelIds.Where(i => i > 0).Distinct().ToList();
        var uit = new Dictionary<int, MateriaalArtikel>();
        if (ids.Count == 0) return uit;
        await using var cn = await OpenAsync();
        foreach (var groep in ids.Chunk(500))
        {
            await using var cmd = new MySqlCommand(
                "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), COALESCE(a.`ArtikelCodeFactory`, ''), " +
                "       " + PrijsNu + ", " +
                "       (SELECT COALESCE(r.`name`, '') FROM `ArtikelSupplier` s LEFT JOIN `Relations` r ON r.`id_supplier` = s.`SupplierID` " +
                "         WHERE s.`ArtikelID` = a.`ArtikelID`" + Voorkeur + ") " +
                "  FROM `Artikelen` a WHERE a.`ArtikelID` IN (" + string.Join(",", groep) + ")", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                uit[r.GetInt32(0)] = new MateriaalArtikel(r.GetInt32(0), S(r, 1), S(r, 2), S(r, 3), M(r, 4), S(r, 5));
        }
        return uit;
    }

    /// <summary>
    /// Per artikel wat er op deze werkorder loopt. Een bestelregel hoort bij de werkorder via zijn eigen werkorder, anders
    /// via die van de bestelling (zoals Ontvangst); toeslagen, correcties, gewiste regels en geannuleerde bestellingen
    /// tellen niet. Alleen lezen.
    /// </summary>
    /// <summary>Dezelfde orderregels als <see cref="StandAsync"/>, nu in geld; een regel zonder regeltotaal heeft nog geen prijs.</summary>
    public async Task<Dictionary<int, MateriaalBedrag>> BedragenAsync(int werkorderId)
    {
        var uit = new Dictionary<int, MateriaalBedrag>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT i.`MDE_ID`, " +
            "       SUM(IF(COALESCE(i.`Totalprice`, 0) <> 0, i.`Totalprice`, 0)), " +
            "       SUM(IF(COALESCE(i.`Totalprice`, 0) <> 0, COALESCE(i.`Quantity ordered`, 0), 0)) " +
            "  FROM `Orderitems` i JOIN `Orders` o ON o.`Order-id` = i.`Order-id` " +
            " WHERE COALESCE(NULLIF(i.`Workorder-ID`, 0), o.`Workorder-id`) = @w AND COALESCE(o.`Status`, 0) <> 7 AND i.`MDE_ID` > 0 " +
            "   AND COALESCE(i.`Toeslag`, 0) = 0 AND COALESCE(i.`Correction`, 0) = 0 AND (i.`ToBeDeleted` = 0 OR i.`ToBeDeleted` IS NULL) " +
            " GROUP BY i.`MDE_ID`", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            uit[r.GetInt32(0)] = new MateriaalBedrag(r.IsDBNull(1) ? 0 : Convert.ToDecimal(r.GetValue(1)), D(r, 2));
        return uit;
    }

    public async Task<Dictionary<int, MateriaalStand>> StandAsync(int werkorderId)
    {
        var uit = new Dictionary<int, MateriaalStand>();
        void Tel(int artikel, double aangevraagd, double besteld, double binnen, double voorraad)
        {
            var s = uit.GetValueOrDefault(artikel, MateriaalStand.Niets);
            uit[artikel] = new MateriaalStand(s.Aangevraagd + aangevraagd, s.Besteld + besteld, s.Binnen + binnen, s.UitVoorraad + voorraad);
        }
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT i.`MDE_ID`, " +
            "       SUM(IF(o.`Status` < 4, COALESCE(i.`Quantity ordered`, 0), 0)), " +
            "       SUM(IF(o.`Status` >= 4, COALESCE(i.`Quantity ordered`, 0), 0)), " +
            "       SUM(IF(o.`Status` >= 4, COALESCE((SELECT SUM(d.`Quantity delivered`) FROM `OrderItemsDelivered` d WHERE d.`OrderItem-id` = i.`Orderitem-id`), 0), 0)) " +
            "  FROM `Orderitems` i JOIN `Orders` o ON o.`Order-id` = i.`Order-id` " +
            " WHERE COALESCE(NULLIF(i.`Workorder-ID`, 0), o.`Workorder-id`) = @w AND COALESCE(o.`Status`, 0) <> 7 AND i.`MDE_ID` > 0 " +
            "   AND COALESCE(i.`Toeslag`, 0) = 0 AND COALESCE(i.`Correction`, 0) = 0 AND (i.`ToBeDeleted` = 0 OR i.`ToBeDeleted` IS NULL) " +
            " GROUP BY i.`MDE_ID`", cn))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) Tel(r.GetInt32(0), D(r, 1), D(r, 2), D(r, 3), 0);
        }
        await using (var cmd = new MySqlCommand(
            "SELECT `Artikel_ID`, SUM(COALESCE(`Aantal`, 0)) FROM `OrderBatch` WHERE `Order_Id` = @w AND `Artikel_ID` > 0 GROUP BY `Artikel_ID`", cn))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) Tel(r.GetInt32(0), D(r, 1), 0, 0, 0);
        }
        await using (var cmd = new MySqlCommand(
            "SELECT `ArtikelID`, SUM(COALESCE(`Aantal`, 0)) FROM `ProjectMaterialsDelivered` WHERE `WorkorderID` = @w AND `ArtikelID` > 0 GROUP BY `ArtikelID`", cn))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) Tel(r.GetInt32(0), 0, 0, 0, D(r, 1));
        }
        return uit;
    }

    /// <summary>De lijst samenstellen uit de regels, de stand en de artikelen (ook voor de geheugenmodus).</summary>
    public static MateriaalLijst Bouw(int werkorderId, DateTime? bevrorenOp, string bevrorenDoor,
        IEnumerable<(int Id, int ArtikelId, double Aantal, string Bron, string Herkomst, string Opmerking, decimal? Prijs, DateTime? PrijsOp)> rijen,
        Dictionary<int, MateriaalStand> stand, Dictionary<int, MateriaalArtikel> artikelen)
    {
        var regels = rijen.Select(x =>
        {
            var a = artikelen.GetValueOrDefault(x.ArtikelId) ?? new MateriaalArtikel(x.ArtikelId, "#" + x.ArtikelId, "(artikel bestaat niet meer)", "", null, "");
            return new MateriaalLijstRegel(x.Id, x.ArtikelId, a.Code, a.Omschrijving, a.CodeFabrikant, x.Aantal, x.Bron, x.Herkomst, x.Opmerking,
                                      x.Prijs, x.PrijsOp, a.Prijs, a.Leverancier);
        }).OrderBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Id).ToList();
        var opLijst = regels.Select(r => r.ArtikelId).ToHashSet();
        return new MateriaalLijst
        {
            WerkorderId = werkorderId, BevrorenOp = bevrorenOp, BevrorenDoor = bevrorenDoor, Regels = regels, Stand = stand,
            NietOpLijst = stand.Keys.Where(k => !opLijst.Contains(k) && artikelen.ContainsKey(k)).Select(k => artikelen[k])
                               .OrderBy(a => a.Code, StringComparer.OrdinalIgnoreCase).ToList(),
        };
    }

    public async Task<MateriaalLijst?> LeesAsync(int werkorderId)
    {
        DateTime? bevroren = null; var door = "";
        var rijen = new List<(int, int, double, string, string, string, decimal?, DateTime?)>();
        await using (var cn = await OpenAsync())
        {
            if (!await TabellenAsync(cn)) return null;
            await using (var cmd = new MySqlCommand(
                "SELECT l.`PrijsBevrorenOp`, COALESCE(w.`NaamVoluit`, '') FROM `MateriaalLijst` l " +
                "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = l.`PrijsBevrorenDoor` WHERE l.`WerkorderID` = @w", cn))
            {
                cmd.Parameters.AddWithValue("@w", werkorderId);
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync() && !r.IsDBNull(0)) { bevroren = r.GetDateTime(0); door = S(r, 1); }
            }
            await using (var cmd = new MySqlCommand(
                "SELECT `MateriaalRegelID`, `ArtikelID`, `Aantal`, `Bron`, `Herkomst`, `Opmerking`, `PrijsPerStuk`, `PrijsOp` " +
                "  FROM `MateriaalRegel` WHERE `WerkorderID` = @w AND `Vervallen` = 0", cn))
            {
                cmd.Parameters.AddWithValue("@w", werkorderId);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    rijen.Add((r.GetInt32(0), r.GetInt32(1), D(r, 2), S(r, 3), S(r, 4), S(r, 5), M(r, 6), r.IsDBNull(7) ? null : r.GetDateTime(7)));
            }
        }
        var stand = await StandAsync(werkorderId);
        var artikelen = await ArtikelenAsync(rijen.Select(x => x.Item2).Concat(stand.Keys));
        return Bouw(werkorderId, bevroren, door, rijen, stand, artikelen);
    }

    public async Task VoegToeAsync(int werkorderId, int artikelId, double aantal, string opmerking, int? door)
    {
        if (aantal <= 0) throw new InvalidOperationException("Geen juist aantal ingevoerd.");
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) throw new InvalidOperationException(Script);
        await using var tx = await cn.BeginTransactionAsync();
        await using (var kop = new MySqlCommand(
            "INSERT IGNORE INTO `MateriaalLijst` (`WerkorderID`, `AangemaaktOp`, `AangemaaktDoor`) VALUES (@w, NOW(), @door)", cn, tx))
        {
            kop.Parameters.AddWithValue("@w", werkorderId);
            kop.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            await kop.ExecuteNonQueryAsync();
        }
        // staat het artikel er al als handmatige regel, dan het aantal ophogen
        await using (var meer = new MySqlCommand(
            "UPDATE `MateriaalRegel` SET `Aantal` = `Aantal` + @n, `GewijzigdOp` = NOW(), `GewijzigdDoor` = @door " +
            " WHERE `WerkorderID` = @w AND `ArtikelID` = @a AND `Bron` = 'MAN' AND `Vervallen` = 0 ORDER BY `MateriaalRegelID` LIMIT 1", cn, tx))
        {
            meer.Parameters.AddWithValue("@w", werkorderId);
            meer.Parameters.AddWithValue("@a", artikelId);
            meer.Parameters.AddWithValue("@n", aantal);
            meer.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            if (await meer.ExecuteNonQueryAsync() > 0) { await tx.CommitAsync(); return; }
        }
        // een regel op een bevroren lijst krijgt meteen de prijs van vandaag
        await using (var cmd = new MySqlCommand(
            "INSERT INTO `MateriaalRegel` (`WerkorderID`, `ArtikelID`, `Aantal`, `Bron`, `Opmerking`, `PrijsPerStuk`, `PrijsOp`, `AangemaaktOp`, `AangemaaktDoor`) " +
            "SELECT @w, a.`ArtikelID`, @n, 'MAN', @o, " +
            "       IF(l.`PrijsBevrorenOp` IS NULL, NULL, " + PrijsNu + "), IF(l.`PrijsBevrorenOp` IS NULL, NULL, NOW()), NOW(), @door " +
            "  FROM `Artikelen` a JOIN `MateriaalLijst` l ON l.`WerkorderID` = @w WHERE a.`ArtikelID` = @a", cn, tx))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            cmd.Parameters.AddWithValue("@a", artikelId);
            cmd.Parameters.AddWithValue("@n", aantal);
            cmd.Parameters.AddWithValue("@o", Kort(opmerking));
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            if (await cmd.ExecuteNonQueryAsync() == 0) throw new InvalidOperationException("Dit artikel bestaat niet (meer).");
        }
        await tx.CommitAsync();
    }

    private static string Kort(string tekst) { var t = (tekst ?? "").Trim(); return t.Length > 200 ? t[..200] : t; }

    public async Task ZetAantalAsync(int regelId, double aantal, int? door)
    {
        if (aantal <= 0) throw new InvalidOperationException("Geen juist aantal ingevoerd.");
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `MateriaalRegel` SET `Aantal` = @n, `GewijzigdOp` = NOW(), `GewijzigdDoor` = @door WHERE `MateriaalRegelID` = @id", cn);
        cmd.Parameters.AddWithValue("@n", aantal);
        cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", regelId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task ZetOpmerkingAsync(int regelId, string opmerking, int? door)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `MateriaalRegel` SET `Opmerking` = @o, `GewijzigdOp` = NOW(), `GewijzigdDoor` = @door WHERE `MateriaalRegelID` = @id", cn);
        cmd.Parameters.AddWithValue("@o", Kort(opmerking));
        cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", regelId);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Alleen een handmatige regel gaat echt weg; een regel uit een import (stap 2) vervalt met zijn import.</summary>
    public async Task VerwijderAsync(int regelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `MateriaalRegel` WHERE `MateriaalRegelID` = @id AND `Bron` = 'MAN'", cn);
        cmd.Parameters.AddWithValue("@id", regelId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<int> BevriesAsync(IReadOnlyCollection<int> werkorderIds, int? door)
    {
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) throw new InvalidOperationException(Script);
        var n = 0;
        foreach (var w in werkorderIds.Distinct())
        {
            await using var tx = await cn.BeginTransactionAsync();
            await using (var kop = new MySqlCommand(
                "INSERT INTO `MateriaalLijst` (`WerkorderID`, `PrijsBevrorenOp`, `PrijsBevrorenDoor`, `AangemaaktOp`, `AangemaaktDoor`) " +
                "VALUES (@w, NOW(), @door, NOW(), @door) " +
                "ON DUPLICATE KEY UPDATE `PrijsBevrorenDoor` = IF(`PrijsBevrorenOp` IS NULL, VALUES(`PrijsBevrorenDoor`), `PrijsBevrorenDoor`), " +
                "                        `PrijsBevrorenOp` = COALESCE(`PrijsBevrorenOp`, VALUES(`PrijsBevrorenOp`))", cn, tx))
            {
                kop.Parameters.AddWithValue("@w", w);
                kop.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
                if (await kop.ExecuteNonQueryAsync() > 0) n++;      // 0 = de lijst was al bevroren
            }
            // alleen regels zonder prijs: een lijst die al bevroren was houdt zijn prijzen
            await using (var cmd = new MySqlCommand(
                "UPDATE `MateriaalRegel` m JOIN `Artikelen` a ON a.`ArtikelID` = m.`ArtikelID` JOIN `MateriaalLijst` l ON l.`WerkorderID` = m.`WerkorderID` " +
                "   SET m.`PrijsPerStuk` = " + PrijsNu + ", m.`PrijsOp` = l.`PrijsBevrorenOp` " +
                " WHERE m.`WerkorderID` = @w AND m.`PrijsOp` IS NULL", cn, tx))
            {
                cmd.Parameters.AddWithValue("@w", w);
                await cmd.ExecuteNonQueryAsync();
            }
            await tx.CommitAsync();
        }
        return n;
    }

    public async Task HefBevriezingOpAsync(int werkorderId)
    {
        await using var cn = await OpenAsync();
        if (!await TabellenAsync(cn)) return;
        await using var tx = await cn.BeginTransactionAsync();
        await using (var kop = new MySqlCommand("UPDATE `MateriaalLijst` SET `PrijsBevrorenOp` = NULL, `PrijsBevrorenDoor` = NULL WHERE `WerkorderID` = @w", cn, tx))
        {
            kop.Parameters.AddWithValue("@w", werkorderId);
            await kop.ExecuteNonQueryAsync();
        }
        await using (var cmd = new MySqlCommand("UPDATE `MateriaalRegel` SET `PrijsPerStuk` = NULL, `PrijsOp` = NULL WHERE `WerkorderID` = @w", cn, tx))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }
}
