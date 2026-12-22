using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Voorraad van exemplaren (wens Peter 21-12-2026; script ExemplaarVoorraad_MariaDB.sql). Een halffabricaat of robot krijgt
/// aan het eind van de productie een serienummer en gaat dan de bak in: de voorraad van het artikel van zijn type
/// (ProductNameExtra.ArtikelID) gaat +1 op een plek, Producten weet welke serienummers het zijn.
///
/// Een exemplaar hoort op voorraad als het gereed is (status Product gereed / OK), niet ingebouwd (ParentProductenID leeg),
/// niet geleverd en niet gewist. <see cref="BijwerkenAsync"/> vergelijkt dat met ProductVoorraad (waar hij nu meetelt) en
/// boekt alleen het verschil: +1 op de vaste plek van het type (of de gekozen plek), -1 op de plek waar hij stond. Zo kan
/// elke route (gereed melden, terugzetten, inbouwen, uitbouwen, status met de hand, wissen, pakbon) hem gewoon aanroepen
/// en telt niets dubbel. Zonder het script doet hij niets.
/// </summary>
public class ExemplaarVoorraad
{
    /// <summary>VoorraadStatus 1 = Nieuw.</summary>
    private const int StatusNieuw = 1;
    private const int EventHand = 2;

    private readonly string? _cs;
    private readonly IProductRepository _producten;
    private readonly ILokatieRepository _lokaties;
    private readonly IConfiguration _config;
    private readonly ILogger<ExemplaarVoorraad> _log;
    private bool _aanwezig;
    private int? _event;

    public ExemplaarVoorraad(IConfiguration config, IProductRepository producten, ILokatieRepository lokaties, ILogger<ExemplaarVoorraad> log)
    {
        _cs = config.GetConnectionString("MDE");
        _config = config; _producten = producten; _lokaties = lokaties; _log = log;
    }

    private bool Database => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private static int? IN(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();

    public async Task<bool> AanwezigAsync()
    {
        if (_aanwezig) return true;
        if (!Database) return false;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT (SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ProductVoorraad') " +
                "     + (SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ProductNameExtra' AND COLUMN_NAME = 'VoorraadLocationID')", cn);
            _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
        }
        catch { }
        return _aanwezig;
    }

    private async Task<int> EventAsync(MySqlConnection cn)
    {
        if (_event is int e) return e;
        await using var cmd = new MySqlCommand("SELECT `VoorraadMutatieEventID` FROM `VoorraadMutatieEvent` WHERE `EventAfkorting` = 'PRODUCTIE' LIMIT 1", cn);
        var v = await cmd.ExecuteScalarAsync();
        _event = v is null or DBNull ? EventHand : Convert.ToInt32(v);
        return _event.Value;
    }

    private string GereedNaam => _config["Productie:GereedStatus"] ?? "Gereed";
    private string OkKort => _config["Productie:OkStatus"] ?? "OK";

    /// <summary>Wat het scherm bij gereed melden toont: heeft het type een artikel, en wat is de vaste plek.</summary>
    public record Info(int TypeId, int? ArtikelId, int? VastePlek, string VastePlekNaam, bool OpVoorraad, string HuidigePlekNaam);

    public async Task<Info?> InfoAsync(int productId)
    {
        if (!await AanwezigAsync()) return null;
        int typeId; int? artikel, vast, huidig;
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductNameID`, x.`ArtikelID`, x.`VoorraadLocationID`, v.`LocationID` FROM `Producten` p " +
            "  LEFT JOIN `ProductNameExtra` x ON x.`ProductNameID` = p.`ProductNameID` " +
            "  LEFT JOIN `ProductVoorraad` v ON v.`ProductenID` = p.`ProductenID` WHERE p.`ProductenID` = @p", cn))
        {
            cmd.Parameters.AddWithValue("@p", productId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            typeId = r.GetInt32(0); artikel = IN(r, 1); vast = IN(r, 2); huidig = IN(r, 3);
        }
        var boom = await _lokaties.BoomAsync();
        return new Info(typeId, artikel, vast, vast is int v1 ? boom.Leesbaar(v1) : "", huidig is not null, huidig is int h ? boom.Leesbaar(h) : "");
    }

    /// <summary>De vaste plek van een type (of leeg).</summary>
    public async Task ZetVastePlekAsync(int typeId, int? lokatieId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT INTO `ProductNameExtra` (`ProductNameID`, `VoorraadLocationID`) VALUES (@t, @l) ON DUPLICATE KEY UPDATE `VoorraadLocationID` = @l", cn);
        cmd.Parameters.AddWithValue("@t", typeId);
        cmd.Parameters.AddWithValue("@l", (object?)lokatieId ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Per type de vaste plek (typeId → lokatie).</summary>
    public async Task<Dictionary<int, int>> VastePlekkenAsync()
    {
        var uit = new Dictionary<int, int>();
        if (!await AanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("SELECT `ProductNameID`, `VoorraadLocationID` FROM `ProductNameExtra` WHERE `VoorraadLocationID` IS NOT NULL", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit[r.GetInt32(0)] = r.GetInt32(1);
        return uit;
    }

    /// <summary>
    /// De voorraad van dit exemplaar in orde brengen. <paramref name="plek"/> = de gekozen plek bij gereed melden (anders de
    /// vaste plek van het type); staat hij al op voorraad op een andere plek, dan wordt hij verplaatst. Geeft een korte zin
    /// voor het scherm, of null als er niets veranderde.
    /// </summary>
    public async Task<string?> BijwerkenAsync(int productId, int? door, int? plek = null)
    {
        if (!await AanwezigAsync()) return null;
        try { return await BijwerkenIntern(productId, door, plek); }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Voorraad van exemplaar {Id} niet bijgewerkt", productId);
            return "Let op: voorraad niet bijgewerkt: " + ex.Message;
        }
    }

    private async Task<string?> BijwerkenIntern(int productId, int? door, int? plek)
    {
        bool hoort; int? artikel, vast; string waarom;
        (int Artikel, int Lokatie, int? Status)? nu = null;
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT COALESCE(p.`isDeleted`, 0), p.`ParentProductenID`, UPPER(COALESCE(s.`StatusShort`, '')), COALESCE(s.`Status`, ''), " +
            "       x.`ArtikelID`, x.`VoorraadLocationID`, v.`ArtikelID`, v.`LocationID`, v.`VoorraadStatusID` " +
            "  FROM `Producten` p LEFT JOIN `ProductStatus` s ON s.`ProductStatusID` = p.`ProductStatusID` " +
            "  LEFT JOIN `ProductNameExtra` x ON x.`ProductNameID` = p.`ProductNameID` " +
            "  LEFT JOIN `ProductVoorraad` v ON v.`ProductenID` = p.`ProductenID` WHERE p.`ProductenID` = @p", cn))
        {
            cmd.Parameters.AddWithValue("@p", productId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            var gewist = Convert.ToInt64(r.GetValue(0)) != 0;
            var ingebouwd = !r.IsDBNull(1);
            var kort = S(r, 2);
            var gereed = kort == OkKort.ToUpperInvariant() || S(r, 3).Contains(GereedNaam, StringComparison.OrdinalIgnoreCase);
            hoort = !gewist && !ingebouwd && gereed && kort != "GELEVERD";
            waarom = gewist ? "gewist" : ingebouwd ? "ingebouwd" : kort == "GELEVERD" ? "geleverd" : "niet meer gereed";
            artikel = IN(r, 4); vast = IN(r, 5);
            if (!r.IsDBNull(6)) nu = (r.GetInt32(6), r.GetInt32(7), IN(r, 8));
        }

        var ev = await EventAsync(cn);
        var boom = await _lokaties.BoomAsync();

        if (!hoort)
        {
            if (nu is not { } n) return null;
            await MutatieAsync(cn, n.Artikel, -1, n.Lokatie, n.Status, door, ev);
            await VerwijderAsync(cn, productId);
            await Historie(productId, $"Van de voorraad af ({waarom}): -1 op {boom.Leesbaar(n.Lokatie)}", door);
            return $"Van de voorraad af ({waarom}).";
        }

        if (artikel is not int a)
            return nu is null ? "Niet op voorraad gezet: dit type heeft geen artikel (Producttypen, artikel koppelen)." : null;
        var doel = plek ?? nu?.Lokatie ?? vast;
        if (doel is not int d)
            return "Niet op voorraad gezet: dit type heeft nog geen vaste plek (Productieplanning, per type).";

        if (nu is { } oud)
        {
            if (oud.Lokatie == d && oud.Artikel == a) return null;      // staat al goed
            await MutatieAsync(cn, oud.Artikel, -1, oud.Lokatie, oud.Status, door, ev);
            await VerwijderAsync(cn, productId);
        }
        var id = await MutatieAsync(cn, a, +1, d, StatusNieuw, door, ev);
        await using (var ins = new MySqlCommand(
            "INSERT INTO `ProductVoorraad` (`ProductenID`, `ArtikelID`, `LocationID`, `VoorraadStatusID`, `VoorraadMutatiesID`, `Op`, `Door`) " +
            "VALUES (@p, @a, @l, @s, @m, NOW(), @d)", cn))
        {
            ins.Parameters.AddWithValue("@p", productId);
            ins.Parameters.AddWithValue("@a", a);
            ins.Parameters.AddWithValue("@l", d);
            ins.Parameters.AddWithValue("@s", StatusNieuw);
            ins.Parameters.AddWithValue("@m", id);
            ins.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
            await ins.ExecuteNonQueryAsync();
        }
        var naam = boom.Leesbaar(d);
        await Historie(productId, nu is null ? $"Op voorraad: +1 op {naam}" : $"Verplaatst naar {naam}", door);
        return nu is null ? $"Op voorraad gezet: {naam}." : $"Verplaatst naar {naam}.";
    }

    private static async Task<int> MutatieAsync(MySqlConnection cn, int artikel, int mutatie, int lokatie, int? status, int? door, int ev)
    {
        await using var cmd = new MySqlCommand(
            "INSERT INTO `VoorraadMutaties` (`ArtikelID`, `Mutatie`, `MutatieOp`, `MutatieDoor`, `VoorraadMutatieEventID`, `LocationID`, `VoorraadStatusID`) " +
            "VALUES (@a, @m, NOW(), @d, @e, @l, @s); SELECT LAST_INSERT_ID();", cn);
        cmd.Parameters.AddWithValue("@a", artikel);
        cmd.Parameters.AddWithValue("@m", (double)mutatie);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@e", ev);
        cmd.Parameters.AddWithValue("@l", lokatie);
        cmd.Parameters.AddWithValue("@s", (object?)status ?? DBNull.Value);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task VerwijderAsync(MySqlConnection cn, int productId)
    {
        await using var cmd = new MySqlCommand("DELETE FROM `ProductVoorraad` WHERE `ProductenID` = @p", cn);
        cmd.Parameters.AddWithValue("@p", productId);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task Historie(int productId, string tekst, int? door)
    {
        try { await _producten.VoegHistorieToeAsync(productId, tekst.Length > 250 ? tekst[..250] : tekst, ProductVelden.HistorieLevensloop, door); }
        catch { }
    }

    /// <summary>
    /// Alle exemplaren van een type bijwerken (ook de beginstand: wat nu gereed en vrij is gaat op de vaste plek). Geeft hoeveel
    /// er op voorraad kwamen en hoeveel eraf gingen, en een reden als er niets kon. Alleen exemplaren zonder klant of met een
    /// eigen BV als klant: een exemplaar met een externe klant (bv. 34 MPR-1 van Viscon op Product gereed) staat al bij die
    /// klant en is alleen nooit op Geleverd gezet. Wat al op voorraad staat wordt altijd bijgewerkt.
    /// </summary>
    public async Task<string> BijwerkenTypeAsync(int typeId, int? door)
    {
        if (!await AanwezigAsync()) return "Voer eerst ExemplaarVoorraad_MariaDB.sql uit.";
        var ids = new List<int>();
        await using (var cn = await OpenAsync())
        await using (var cmd = new MySqlCommand(
            "SELECT p.`ProductenID` FROM `Producten` p LEFT JOIN `Relations` k ON k.`id_supplier` = p.`KlantID` " +
            " WHERE p.`ProductNameID` = @t AND (p.`KlantID` IS NULL OR COALESCE(k.`Werkmaatschappij`, 0) <> 0 " +
            "       OR EXISTS (SELECT 1 FROM `ProductVoorraad` v WHERE v.`ProductenID` = p.`ProductenID`))", cn))
        {
            cmd.Parameters.AddWithValue("@t", typeId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) ids.Add(r.GetInt32(0));
        }
        int op = 0, af = 0;
        string? reden = null;
        foreach (var id in ids)
        {
            var t = await BijwerkenAsync(id, door);
            if (t is null) continue;
            if (t.StartsWith("Op voorraad")) op++;
            else if (t.StartsWith("Van de voorraad")) af++;
            else reden ??= t;
        }
        if (op == 0 && af == 0) return reden ?? "Niets veranderd: de voorraad klopte al.";
        return $"{op} op voorraad gezet, {af} eraf." + (reden is null ? "" : " " + reden);
    }
}
