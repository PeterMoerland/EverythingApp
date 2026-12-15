using System.Text.RegularExpressions;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Eén regel van een bestelling bij een extern platform, zoals de koppeling hem nodig heeft.</summary>
/// <param name="ExternNummer">Het nummer van de bestelling bij het platform (bij JLC het W-nummer).</param>
/// <param name="ArtikelId">Het MDE-artikelnummer van de regel, of null als dat niet te herkennen is.</param>
public sealed record ExterneRegel(string ExternNummer, int? ArtikelId, int Aantal, DateTime? Datum);

/// <summary>Hoe een PO bij een externe bestelling gevonden is.</summary>
public enum PoKoppelSoort
{
    /// <summary>Met de hand gekoppeld (PO-nummer ingetypt).</summary>
    Hand,
    /// <summary>Een voorstel van de app, bevestigd met Koppelen.</summary>
    Bevestigd,
    /// <summary>Het externe nummer staat in de opmerking van de PO.</summary>
    Opmerking,
    /// <summary>Alle artikelnummers van de bestelling staan in deze PO.</summary>
    Artikelen,
    /// <summary>Een deel van de artikelnummers staat in deze PO: alleen een voorstel.</summary>
    Voorstel,
}

/// <summary>Een PO bij een externe bestelling, met hoe hij gevonden is en wat er niet klopt.</summary>
/// <param name="Gevonden">Hoeveel artikelnummers van de bestelling in de PO staan.</param>
/// <param name="Totaal">Hoeveel herkende artikelnummers de bestelling heeft.</param>
/// <param name="Afwijking">Leeg als alles klopt; anders in gewone taal wat er afwijkt (aantallen, ontbrekende artikelen).</param>
public sealed record PoMatch(int OrderId, PoKoppelSoort Soort, int Gevonden, int Totaal, string Afwijking)
{
    /// <summary>Wie de PO heeft aangemaakt (de besteller); leeg = onbekend (wens Peter 15-12-2026).</summary>
    public string Besteller { get; init; } = "";
    /// <summary>
    /// De regels van de PO met een MDE-nummer: nummer en omschrijving. Voor het plaatje van een opdracht waarvan het
    /// bestand geen MDE-nummer in zijn naam heeft (15-12-2026): dan zoeken op de omschrijving van de PO-regel.
    /// </summary>
    public IReadOnlyList<(int ArtikelId, string Omschrijving)> Regels { get; init; } = Array.Empty<(int, string)>();

    /// <summary>Het artikel van de PO-regel waarvan de omschrijving in de bestandsnaam staat; de langste omschrijving wint.</summary>
    public int? ArtikelBij(string bestand)
    {
        var naam = System.IO.Path.GetFileNameWithoutExtension(bestand ?? "").Trim();
        if (naam.Length == 0) return null;
        var beste = Regels.Where(r => r.Omschrijving.Length >= 4 && naam.Contains(r.Omschrijving, StringComparison.OrdinalIgnoreCase))
                          .OrderByDescending(r => r.Omschrijving.Length).ToList();
        // twee verschillende artikelen met een even lange omschrijving: niet gokken
        if (beste.Count == 0 || beste.Count > 1 && beste[1].Omschrijving.Length == beste[0].Omschrijving.Length && beste[1].ArtikelId != beste[0].ArtikelId) return null;
        return beste[0].ArtikelId;
    }
    public bool Zeker => Soort != PoKoppelSoort.Voorstel;
    public bool Bewaard => Soort is PoKoppelSoort.Hand or PoKoppelSoort.Bevestigd;
    public string SoortTekst => Soort switch
    {
        PoKoppelSoort.Hand => "met de hand gekoppeld",
        PoKoppelSoort.Bevestigd => "voorstel bevestigd",
        PoKoppelSoort.Opmerking => "het nummer staat in de opmerking van de PO",
        PoKoppelSoort.Artikelen => $"alle {Totaal} artikelen staan in de PO",
        _ => $"{Gevonden} van de {Totaal} artikelen staan in de PO",
    };
}

/// <summary>Wat er bij één externe bestelling aan PO's hoort.</summary>
public sealed record PoKoppeling(string ExternNummer, List<PoMatch> Gekoppeld, PoMatch? Voorstel)
{
    public bool GeenPo => Gekoppeld.Count == 0;
}

/// <summary>
/// Bestellingen bij externe platforms (JLC3DP, later andere printbedrijven) koppelen aan PO's (wens Peter 9-12-2026).
/// Zeker = het externe nummer in de opmerking van de PO, of alle artikelnummers in één PO: dat wordt elke keer bepaald,
/// niet bewaard. Met de hand gekoppeld of een bevestigd voorstel staat in ExterneOrderKoppeling (script
/// ExterneOrderKoppeling_MariaDB.sql). Gezocht wordt bij de relaties van het platform (ExternPlatformRelatie).
/// </summary>
public class ExterneOrders(IConfiguration config)
{
    private readonly string? _cs = config.GetConnectionString("MDE");
    private bool? _tabel;

    public bool Beschikbaar => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    /// <summary>Is het script gedraaid (met de hand koppelen kan)? Pas onthouden als het zo is.</summary>
    public async Task<bool> TabelAanwezigAsync()
    {
        if (_tabel == true) return true;
        if (!Beschikbaar) return false;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() " +
                "AND TABLE_NAME IN ('ExterneOrderKoppeling', 'ExternPlatformRelatie')", cn);
            var ja = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
            if (ja) _tabel = true;
            return ja;
        }
        catch { return false; }
    }

    /// <summary>De relaties (leveranciers) van een platform; zonder regels de relaties waarvan de naam met JLC begint.</summary>
    public async Task<List<int>> RelatiesAsync(string bron)
    {
        var uit = new List<int>();
        await using var cn = await OpenAsync();
        if (await TabelAanwezigAsync())
        {
            await using var cmd = new MySqlCommand("SELECT RelatieID FROM ExternPlatformRelatie WHERE Bron = @b", cn);
            cmd.Parameters.AddWithValue("@b", bron);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) uit.Add(r.GetInt32(0));
        }
        if (uit.Count == 0 && bron.StartsWith("JLC", StringComparison.OrdinalIgnoreCase))
        {
            await using var cmd = new MySqlCommand("SELECT id_supplier FROM Relations WHERE name LIKE 'JLC%'", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) uit.Add(r.GetInt32(0));
        }
        return uit;
    }

    private sealed record Po(int Id, DateTime? Aangemaakt, string Opmerking, Dictionary<int, decimal> Artikelen, string Besteller = "")
    {
        public List<(int ArtikelId, string Omschrijving)> Regels { get; } = new();
    }

    /// <summary>De PO's (niet geannuleerd) van de relaties van de laatste 14 maanden, met hun artikelen en aantallen.</summary>
    private async Task<List<Po>> PosAsync(List<int> relaties)
    {
        var uit = new Dictionary<int, Po>();
        if (relaties.Count == 0) return new();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT o.`Order-id`, o.`Creation date`, IFNULL(o.Remark, ''), i.MDE_ID, i.`Quantity ordered`, IFNULL(w.`NaamVoluit`, ''), IFNULL(i.`Description`, '') " +
            "FROM Orders o LEFT JOIN Orderitems i ON i.`Order-id` = o.`Order-id` " +
            "LEFT JOIN Werknemers w ON w.`Werknemer-id` = o.`Created by` " +
            $"WHERE o.Supplier IN ({string.Join(",", relaties)}) AND IFNULL(o.Status, 0) < 7 " +
            "  AND o.`Creation date` > DATE_SUB(CURDATE(), INTERVAL 14 MONTH)", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var id = r.GetInt32(0);
            if (!uit.TryGetValue(id, out var po))
                uit[id] = po = new Po(id, r.IsDBNull(1) ? null : r.GetDateTime(1), r.GetString(2), new(), r.GetString(5).Trim());
            if (!r.IsDBNull(3) && int.TryParse(r.GetValue(3).ToString(), out var art) && art > 0)
            {
                var aantal = r.IsDBNull(4) ? 0 : Convert.ToDecimal(r.GetValue(4));
                po.Artikelen[art] = po.Artikelen.GetValueOrDefault(art) + aantal;
                if (r.GetString(6).Trim() is { Length: > 0 } oms) po.Regels.Add((art, oms));
            }
        }
        return uit.Values.ToList();
    }

    /// <summary>De bewaarde koppelingen van een platform: extern nummer -> (PO, hoe).</summary>
    private async Task<List<(string Extern, int OrderId, string Hoe)>> BewaardAsync(string bron, int? orderId = null)
    {
        var uit = new List<(string, int, string)>();
        if (!await TabelAanwezigAsync()) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("SELECT ExternNummer, OrderID, Hoe FROM ExterneOrderKoppeling WHERE Bron = @b" +
            (orderId is null ? "" : " AND OrderID = @o"), cn);
        cmd.Parameters.AddWithValue("@b", bron);
        if (orderId is not null) cmd.Parameters.AddWithValue("@o", orderId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit.Add((r.GetString(0), r.GetInt32(1), r.GetString(2)));
        return uit;
    }

    /// <summary>Per externe bestelling de PO's die erbij horen, en anders een voorstel.</summary>
    public async Task<Dictionary<string, PoKoppeling>> BepaalAsync(string bron, IEnumerable<ExterneRegel> regels)
    {
        var relaties = await RelatiesAsync(bron);
        var pos = await PosAsync(relaties);
        var bewaard = await BewaardAsync(bron);
        var uit = new Dictionary<string, PoKoppeling>();
        foreach (var groep in regels.Where(r => r.ExternNummer.Length > 0).GroupBy(r => r.ExternNummer))
        {
            var nummer = groep.Key;
            // de aantallen per artikel in de externe bestelling
            var artikelen = groep.Where(r => r.ArtikelId is not null).GroupBy(r => r.ArtikelId!.Value)
                .ToDictionary(g => g.Key, g => (decimal)g.Sum(r => r.Aantal));
            var datum = groep.Min(r => r.Datum);
            var gekoppeld = new List<PoMatch>();

            foreach (var b in bewaard.Where(b => b.Extern == nummer))
            {
                var po = pos.FirstOrDefault(p => p.Id == b.OrderId);
                var soort = b.Hoe == "voorstel" ? PoKoppelSoort.Bevestigd : PoKoppelSoort.Hand;
                gekoppeld.Add(Match(b.OrderId, soort, artikelen, po));
            }
            foreach (var po in pos.Where(p => p.Opmerking.Contains(nummer, StringComparison.OrdinalIgnoreCase)))
                if (gekoppeld.All(g => g.OrderId != po.Id)) gekoppeld.Add(Match(po.Id, PoKoppelSoort.Opmerking, artikelen, po));

            PoMatch? voorstel = null;
            if (gekoppeld.Count == 0 && artikelen.Count > 0)
            {
                // de PO met de meeste artikelen van deze bestelling; bij gelijk de PO die het dichtst bij de datum is gemaakt
                var beste = pos.Select(p => (Po: p, Raak: artikelen.Keys.Count(p.Artikelen.ContainsKey)))
                    .Where(x => x.Raak > 0)
                    .OrderByDescending(x => x.Raak)
                    .ThenBy(x => datum is null || x.Po.Aangemaakt is null ? double.MaxValue : Math.Abs((x.Po.Aangemaakt.Value - datum.Value).TotalDays))
                    .FirstOrDefault();
                if (beste.Po is not null)
                {
                    if (beste.Raak == artikelen.Count) gekoppeld.Add(Match(beste.Po.Id, PoKoppelSoort.Artikelen, artikelen, beste.Po));
                    else voorstel = Match(beste.Po.Id, PoKoppelSoort.Voorstel, artikelen, beste.Po);
                }
            }
            uit[nummer] = new PoKoppeling(nummer, gekoppeld, voorstel);
        }
        return uit;
    }

    /// <summary>Hoeveel artikelen van de bestelling in de PO staan en wat er afwijkt.</summary>
    private static PoMatch Match(int orderId, PoKoppelSoort soort, Dictionary<int, decimal> artikelen, Po? po)
    {
        if (po is null) return new PoMatch(orderId, soort, 0, artikelen.Count, artikelen.Count > 0 ? "de PO is niet gevonden bij de leveranciers van dit platform" : "");
        // een PO met alleen een verzamelregel ("JLC order W…", zonder artikelnummers): niets te vergelijken
        if (po.Artikelen.Count == 0) return new PoMatch(orderId, soort, 0, artikelen.Count, "") { Besteller = po.Besteller, Regels = po.Regels };
        var ontbreekt = artikelen.Keys.Where(a => !po.Artikelen.ContainsKey(a)).OrderBy(a => a).ToList();
        var anders = artikelen.Where(a => po.Artikelen.TryGetValue(a.Key, out var n) && n != a.Value)
            .OrderBy(a => a.Key).Select(a => $"{a.Key} (PO {po.Artikelen[a.Key]:0.##}, besteld {a.Value:0.##})").ToList();
        var delen = new List<string>();
        if (ontbreekt.Count > 0) delen.Add((ontbreekt.Count == 1 ? "niet in de PO: " : $"{ontbreekt.Count} niet in de PO: ") + string.Join(", ", ontbreekt.Take(6)) + (ontbreekt.Count > 6 ? " …" : ""));
        if (anders.Count > 0) delen.Add("ander aantal: " + string.Join(", ", anders.Take(4)) + (anders.Count > 4 ? " …" : ""));
        return new PoMatch(orderId, soort, artikelen.Count - ontbreekt.Count, artikelen.Count, string.Join("; ", delen)) { Besteller = po.Besteller, Regels = po.Regels };
    }

    /// <summary>De externe bestellingen die (zeker) bij een PO horen, voor het scherm Bestellingen.</summary>
    public async Task<List<(string ExternNummer, PoMatch Match)>> BijPoAsync(string bron, int orderId, IEnumerable<ExterneRegel> regels)
    {
        var alles = await BepaalAsync(bron, regels);
        return alles.Values.SelectMany(k => k.Gekoppeld.Where(g => g.OrderId == orderId).Select(g => (k.ExternNummer, g)))
            .OrderByDescending(x => x.ExternNummer).ToList();
    }

    /// <summary>Hoort de leverancier bij dit platform?</summary>
    public async Task<bool> IsPlatformRelatieAsync(string bron, int? relatie)
        => relatie is not null && Beschikbaar && (await RelatiesAsync(bron)).Contains(relatie.Value);

    /// <summary>Koppelen: hoe = "hand" (PO-nummer ingetypt) of "voorstel" (bevestigd). Geeft een foutmelding of null.</summary>
    public async Task<string?> KoppelAsync(string bron, string externNummer, int orderId, string hoe, int? door)
    {
        if (!await TabelAanwezigAsync()) return "Het script ExterneOrderKoppeling_MariaDB.sql is nog niet gedraaid.";
        await using var cn = await OpenAsync();
        await using (var bestaat = new MySqlCommand("SELECT COUNT(*) FROM Orders WHERE `Order-id` = @o", cn))
        {
            bestaat.Parameters.AddWithValue("@o", orderId);
            if (Convert.ToInt32(await bestaat.ExecuteScalarAsync()) == 0) return $"PO-{orderId} bestaat niet.";
        }
        await using var cmd = new MySqlCommand("INSERT IGNORE INTO ExterneOrderKoppeling (Bron, ExternNummer, OrderID, Hoe, Door) " +
            "VALUES (@b, @e, @o, @h, @d)", cn);
        cmd.Parameters.AddWithValue("@b", bron);
        cmd.Parameters.AddWithValue("@e", externNummer);
        cmd.Parameters.AddWithValue("@o", orderId);
        cmd.Parameters.AddWithValue("@h", hoe == "voorstel" ? "voorstel" : "hand");
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
        return null;
    }

    /// <summary>Een bewaarde koppeling weghalen (alleen met de hand gelegd of bevestigd; de rest volgt uit de PO zelf).</summary>
    public async Task LoskoppelenAsync(string bron, string externNummer, int orderId)
    {
        if (!await TabelAanwezigAsync()) return;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM ExterneOrderKoppeling WHERE Bron = @b AND ExternNummer = @e AND OrderID = @o", cn);
        cmd.Parameters.AddWithValue("@b", bron);
        cmd.Parameters.AddWithValue("@e", externNummer);
        cmd.Parameters.AddWithValue("@o", orderId);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>"PO-18748", "po 18748" of "18748" -> 18748.</summary>
    public static int? LeesPoNummer(string? tekst)
    {
        var m = Regex.Match(tekst ?? "", @"(\d{3,7})");
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : null;
    }

    /// <summary>Het MDE-artikelnummer voor in een bestandsnaam ("56959 Roller guide3b MPR.stp"), of null.</summary>
    public static int? ArtikelUitBestand(string? bestand)
    {
        var m = Regex.Match(bestand ?? "", @"^\s*(\d{4,6})(?!\d)");
        return m.Success && int.TryParse(m.Groups[1].Value, out var id) && id < 150000 ? id : null;
    }
}
