using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Van wat op de dragende werkorder (<paramref name="BronWerkorderId"/>) voor dit artikel aangevraagd of besteld is, is
/// <paramref name="Aantal"/> bedoeld voor <paramref name="WerkorderId"/>.
/// </summary>
public record DekkingRegel(int Id, int BronWerkorderId, int ArtikelId, int WerkorderId, double Aantal);

/// <summary>Wat de dekking voor een artikel op een werkorder betekent, voor de uitleg op het scherm.</summary>
/// <param name="Ontvangen">Loopt mee op de bestelling van een andere werkorder.</param>
/// <param name="Afgestaan">Besteld op deze werkorder, bedoeld voor andere.</param>
public record DekkingDeel(double Ontvangen, double Afgestaan, IReadOnlyList<int> Bronnen, IReadOnlyList<int> Ontvangers, IReadOnlyList<int> RegelIds)
{
    public static readonly DekkingDeel Niets = new(0, 0, Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());
}

/// <summary>
/// Samen bestellen over werkorders (stap 4 van projectmaterialen, overleg Peter 5-12-2026). Tabel uit
/// Materiaallijst_Dekking_MariaDB.sql. Een artikel dat op meer werkorders van een project nodig is gaat als een regel
/// de orderbatch in, op de werkorder met het grootste tekort; de dekking legt vast welk deel voor de andere is.
/// </summary>
public interface IMateriaalDekkingRepository
{
    /// <summary>Staat de tabel er (het script gedraaid)?</summary>
    Task<bool> AanwezigAsync();
    /// <summary>Alle dekkingen waarin een van deze werkorders de dragende of de ontvangende is.</summary>
    Task<List<DekkingRegel>> VoorWerkordersAsync(IReadOnlyCollection<int> werkorderIds);
    /// <summary>Dekking erbij; bestaat de combinatie al, dan wordt het aantal opgehoogd.</summary>
    Task VoegToeAsync(int bronWerkorderId, int artikelId, int werkorderId, double aantal, int? door);
    Task VerwijderAsync(int id);

    /// <summary>Alleen in de geheugenmodus: doen alsof dit in de orderbatch staat, zodat de verdeling te zien is.</summary>
    void ProefBatch(int werkorderId, int artikelId, double aantal) { }
    /// <summary>Alleen in de geheugenmodus: wat er zogenaamd in de orderbatch staat, per artikel.</summary>
    IReadOnlyDictionary<int, double> ProefBatchVan(int werkorderId) => new Dictionary<int, double>();
}

/// <summary>Het rekenwerk van de dekking, zonder database.</summary>
public static class MateriaalDekking
{
    /// <summary>Een deel dat van de dragende werkorder naar een andere ging, van <paramref name="Totaal"/> dat daar liep.</summary>
    public record Verdeling(int Bron, int Artikel, int Werkorder, double Deel, double Totaal);

    /// <summary>
    /// De bedragen van samen bestelde regels naar rato meeverdelen (stap 5): gaat een deel van het aantal naar een andere
    /// werkorder, dan gaat hetzelfde deel van het bedrag mee. Wat door afronden over is blijft op de dragende werkorder.
    /// </summary>
    public static void VerdeelBedragen(Dictionary<int, Dictionary<int, MateriaalBedrag>> bedragen, IEnumerable<Verdeling> verdeling)
    {
        var ruw = bedragen.ToDictionary(b => b.Key, b => new Dictionary<int, MateriaalBedrag>(b.Value));
        foreach (var v in verdeling.Where(v => v.Totaal > Klein && ruw.ContainsKey(v.Bron)))
        {
            var b = ruw[v.Bron].GetValueOrDefault(v.Artikel, MateriaalBedrag.Niets);
            var f = Math.Min(1, v.Deel / v.Totaal);
            var bedrag = Math.Round(b.Bedrag * (decimal)f, 2);
            var aantal = b.AantalMetPrijs * f;
            var nu = bedragen[v.Bron].GetValueOrDefault(v.Artikel, MateriaalBedrag.Niets);
            bedragen[v.Bron][v.Artikel] = new(nu.Bedrag - bedrag, Math.Max(0, nu.AantalMetPrijs - aantal));
            if (!bedragen.TryGetValue(v.Werkorder, out var doel)) continue;
            var d = doel.GetValueOrDefault(v.Artikel, MateriaalBedrag.Niets);
            doel[v.Artikel] = new(d.Bedrag + bedrag, d.AantalMetPrijs + aantal);
        }
    }

    private const double Klein = 0.0005;

    /// <summary>
    /// Verdeelt wat op de dragende werkorders loopt over de werkorders waarvoor het bedoeld is. <paramref name="stand"/>
    /// is de stand per werkorder zoals die uit de bestellingen komt en wordt ter plekke aangepast. Regels: de andere
    /// werkorders krijgen hun deel in volgorde van werkorder, hooguit wat er op de dragende werkorder loopt (is de
    /// batchregel verlaagd of weg, dan krimpt de dekking vanzelf mee); wat besteld en binnen is vult eerst de dragende
    /// werkorder en daarna de andere. Uit voorraad blijft waar het is.
    /// </summary>
    public static Dictionary<(int Werkorder, int Artikel), DekkingDeel> PasToe(
        Dictionary<int, Dictionary<int, MateriaalStand>> stand, IEnumerable<DekkingRegel> dekkingen, List<Verdeling>? verdeling = null)
    {
        var delen = new Dictionary<(int, int), (double Ontvangen, double Afgestaan, List<int> Bronnen, List<int> Ontvangers, List<int> Ids)>();
        (double, double, List<int>, List<int>, List<int>) Deel((int, int) k) => delen.TryGetValue(k, out var d) ? d : (0, 0, new(), new(), new());
        // de stand van voor de verdeling: een dragende werkorder verdeelt alleen wat hij zelf besteld heeft
        var ruw = stand.ToDictionary(s => s.Key, s => new Dictionary<int, MateriaalStand>(s.Value));

        foreach (var groep in dekkingen.Where(d => d.Aantal > Klein && d.BronWerkorderId != d.WerkorderId && stand.ContainsKey(d.BronWerkorderId))
                                       .GroupBy(d => (d.BronWerkorderId, d.ArtikelId)))
        {
            var (bron, artikel) = groep.Key;
            var b = ruw[bron].GetValueOrDefault(artikel, MateriaalStand.Niets);
            var rest = b.Aangevraagd + b.Besteld;
            var totaal = rest;
            var regels = groep.OrderBy(d => d.WerkorderId).ToList();
            var eigen = Math.Max(0, rest - regels.Sum(d => d.Aantal));
            var restBesteld = Math.Max(0, b.Besteld - Math.Min(eigen, b.Besteld));
            var restBinnen = Math.Max(0, b.Binnen - Math.Min(Math.Min(eigen, b.Besteld), b.Binnen));
            rest -= eigen;

            foreach (var d in regels)
            {
                var deel = Math.Min(d.Aantal, rest);
                var kb = Deel((bron, artikel)); kb.Item4.Add(d.WerkorderId); kb.Item5.Add(d.Id);
                var ko = Deel((d.WerkorderId, artikel)); ko.Item3.Add(bron); ko.Item5.Add(d.Id);
                if (deel > Klein)
                {
                    rest -= deel;
                    verdeling?.Add(new Verdeling(bron, artikel, d.WerkorderId, deel, totaal));
                    var besteld = Math.Min(deel, restBesteld); restBesteld -= besteld;
                    var binnen = Math.Min(besteld, restBinnen); restBinnen -= binnen;
                    Tel(stand, bron, artikel, -(deel - besteld), -besteld, -binnen);
                    if (stand.ContainsKey(d.WerkorderId)) Tel(stand, d.WerkorderId, artikel, deel - besteld, besteld, binnen);
                    kb.Item2 += deel; ko.Item1 += deel;
                }
                delen[(bron, artikel)] = kb; delen[(d.WerkorderId, artikel)] = ko;
            }
        }
        return delen.ToDictionary(d => d.Key, d => new DekkingDeel(d.Value.Ontvangen, d.Value.Afgestaan,
            d.Value.Bronnen.Distinct().ToList(), d.Value.Ontvangers.Distinct().ToList(), d.Value.Ids.Distinct().ToList()));
    }

    private static void Tel(Dictionary<int, Dictionary<int, MateriaalStand>> stand, int werkorder, int artikel, double aangevraagd, double besteld, double binnen)
    {
        var s = stand[werkorder].GetValueOrDefault(artikel, MateriaalStand.Niets);
        stand[werkorder][artikel] = s with
        {
            Aangevraagd = Math.Max(0, s.Aangevraagd + aangevraagd), Besteld = Math.Max(0, s.Besteld + besteld), Binnen = Math.Max(0, s.Binnen + binnen)
        };
    }

    /// <summary>De proefbatch van de geheugenmodus bij de stand optellen (in productie is die leeg).</summary>
    public static void TelProefBatch(Dictionary<int, MateriaalStand> stand, IReadOnlyDictionary<int, double> proef)
    {
        foreach (var (artikel, aantal) in proef)
        {
            var s = stand.GetValueOrDefault(artikel, MateriaalStand.Niets);
            stand[artikel] = s with { Aangevraagd = s.Aangevraagd + aantal };
        }
    }

    /// <summary>
    /// De stand van een werkorder bijwerken met de dekking: wat via een andere werkorder loopt telt hier mee, wat voor
    /// andere bedoeld is telt hier niet. Geeft per artikel de uitleg. Zonder de tabel verandert er niets.
    /// </summary>
    /// <param name="bedragen">De bedragen van de orderregels van deze werkorder; worden mee verdeeld.</param>
    public static async Task<Dictionary<int, DekkingDeel>> PasToeAsync(MateriaalLijst lijst, IMateriaalLijstRepository repo, IMateriaalDekkingRepository dekking,
                                                                      Dictionary<int, MateriaalBedrag>? bedragen = null)
    {
        var leeg = new Dictionary<int, DekkingDeel>();
        if (!await dekking.AanwezigAsync()) return leeg;
        var w = lijst.WerkorderId;
        TelProefBatch(lijst.Stand, dekking.ProefBatchVan(w));
        var regels = await dekking.VoorWerkordersAsync(new[] { w });
        if (regels.Count == 0) return leeg;

        // de andere dragende werkorders: hun stand en al hun dekkingen zijn nodig om de volgorde te kennen
        var bronnen = regels.Select(r => r.BronWerkorderId).Where(b => b != w).Distinct().ToList();
        var stand = new Dictionary<int, Dictionary<int, MateriaalStand>> { [w] = lijst.Stand };
        var geld = new Dictionary<int, Dictionary<int, MateriaalBedrag>>();
        if (bedragen is not null) geld[w] = bedragen;
        foreach (var b in bronnen)
        {
            var s = (await repo.LeesAsync(b))?.Stand ?? new();
            TelProefBatch(s, dekking.ProefBatchVan(b));
            stand[b] = s;
            if (bedragen is not null) geld[b] = await repo.BedragenAsync(b);
        }
        if (bronnen.Count > 0) regels = await dekking.VoorWerkordersAsync(bronnen.Append(w).ToList());
        // ontvangers buiten deze set tellen wel mee in de volgorde, hun stand hoeft niet bijgewerkt
        var verdeling = new List<Verdeling>();
        var delen = PasToe(stand, regels, verdeling);
        if (bedragen is not null) VerdeelBedragen(geld, verdeling);
        return delen.Where(d => d.Key.Werkorder == w).ToDictionary(d => d.Key.Artikel, d => d.Value);
    }
}

public class GeenMateriaalDekkingRepository : IMateriaalDekkingRepository
{
    public Task<bool> AanwezigAsync() => Task.FromResult(false);
    public Task<List<DekkingRegel>> VoorWerkordersAsync(IReadOnlyCollection<int> werkorderIds) => Task.FromResult(new List<DekkingRegel>());
    public Task VoegToeAsync(int bronWerkorderId, int artikelId, int werkorderId, double aantal, int? door) => Task.CompletedTask;
    public Task VerwijderAsync(int id) => Task.CompletedTask;
}

/// <summary>
/// Lokaal testen zonder te schrijven (Materiaal__Geheugen=true): de dekking staat alleen in het geheugen, en omdat er
/// dan ook niets in de orderbatch komt houdt deze klasse een proefbatch bij zodat de verdeling toch te zien is.
/// </summary>
public class GeheugenMateriaalDekkingRepository : IMateriaalDekkingRepository
{
    private readonly List<DekkingRegel> _regels = new();
    private readonly Dictionary<(int Werkorder, int Artikel), double> _batch = new();
    private int _volgend = 1;

    public Task<bool> AanwezigAsync() => Task.FromResult(true);

    public Task<List<DekkingRegel>> VoorWerkordersAsync(IReadOnlyCollection<int> werkorderIds)
    {
        lock (_regels) return Task.FromResult(_regels.Where(r => werkorderIds.Contains(r.BronWerkorderId) || werkorderIds.Contains(r.WerkorderId)).ToList());
    }

    public Task VoegToeAsync(int bronWerkorderId, int artikelId, int werkorderId, double aantal, int? door)
    {
        lock (_regels)
        {
            var i = _regels.FindIndex(r => r.BronWerkorderId == bronWerkorderId && r.ArtikelId == artikelId && r.WerkorderId == werkorderId);
            if (i >= 0) _regels[i] = _regels[i] with { Aantal = _regels[i].Aantal + aantal };
            else _regels.Add(new DekkingRegel(_volgend++, bronWerkorderId, artikelId, werkorderId, aantal));
        }
        return Task.CompletedTask;
    }

    public Task VerwijderAsync(int id) { lock (_regels) _regels.RemoveAll(r => r.Id == id); return Task.CompletedTask; }

    public void ProefBatch(int werkorderId, int artikelId, double aantal)
    {
        lock (_regels) _batch[(werkorderId, artikelId)] = _batch.GetValueOrDefault((werkorderId, artikelId)) + aantal;
    }

    public IReadOnlyDictionary<int, double> ProefBatchVan(int werkorderId)
    {
        lock (_regels) return _batch.Where(b => b.Key.Werkorder == werkorderId).ToDictionary(b => b.Key.Artikel, b => b.Value);
    }
}

public class MySqlMateriaalDekkingRepository : IMateriaalDekkingRepository
{
    private readonly string _cs;
    private bool _aanwezig;
    public MySqlMateriaalDekkingRepository(string connectionString) => _cs = connectionString;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    public async Task<bool> AanwezigAsync()
    {
        if (_aanwezig) return true;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'MateriaalDekking'", cn);
        return _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
    }

    public async Task<List<DekkingRegel>> VoorWerkordersAsync(IReadOnlyCollection<int> werkorderIds)
    {
        var uit = new List<DekkingRegel>();
        var ids = string.Join(",", werkorderIds.Where(i => i > 0).Distinct().DefaultIfEmpty(0));     // alleen getallen
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT `MateriaalDekkingID`, `BronWerkorderID`, `ArtikelID`, `WerkorderID`, `Aantal` FROM `MateriaalDekking` " +
            $" WHERE `BronWerkorderID` IN ({ids}) OR `WerkorderID` IN ({ids}) ORDER BY `MateriaalDekkingID`", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            uit.Add(new DekkingRegel(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), Convert.ToDouble(r.GetValue(4))));
        return uit;
    }

    public async Task VoegToeAsync(int bronWerkorderId, int artikelId, int werkorderId, double aantal, int? door)
    {
        if (aantal <= 0 || bronWerkorderId == werkorderId) return;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO `MateriaalDekking` (`BronWerkorderID`, `ArtikelID`, `WerkorderID`, `Aantal`, `ToegevoegdDoor`) VALUES (@b, @a, @w, @n, @d) " +
            "ON DUPLICATE KEY UPDATE `Aantal` = `Aantal` + VALUES(`Aantal`), `ToegevoegdDoor` = VALUES(`ToegevoegdDoor`), `ToegevoegdOp` = NOW()", cn);
        cmd.Parameters.AddWithValue("@b", bronWerkorderId);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        cmd.Parameters.AddWithValue("@n", aantal);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerwijderAsync(int id)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `MateriaalDekking` WHERE `MateriaalDekkingID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }
}
