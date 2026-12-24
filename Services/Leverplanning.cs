using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een bestelregel van een werkorder, voor de leverplanning.</summary>
/// <param name="Leverdatum">De afgesproken leverdatum van deze regel (Orderitems.Agreed date of delivery).</param>
/// <param name="LaatstBinnen">De laatste ontvangst op deze regel; leeg als er nog niets binnen is.</param>
public record LeverRegel(int RegelId, int OrderId, int OrderStatus, string Leverancier, string OrderOmschrijving, DateOnly? BesteldOp,
                         int ArtikelId, string Code, string Omschrijving, double Besteld, double Geleverd,
                         DateOnly? Leverdatum, DateOnly? LaatstBinnen)
{
    /// <summary>De bestelling is echt besteld (status 4 en hoger); daarvoor is hij nog een aanvraag.</summary>
    public bool IsBesteld => OrderStatus >= 4;
    public bool Binnen => Besteld > 0 && Geleverd >= Besteld - 0.0005;
    public double Open => Math.Max(0, Besteld - Geleverd);
}

/// <summary>
/// Leverplanning van een werkorder (wens Peter 24-12-2026, stap 1): de bestelregels van de werkorder met hun afgesproken
/// leverdatum en wat er al binnen is. Een regel hoort bij de werkorder via zijn eigen werkorder, anders via die van de
/// bestelling (zoals de materiaallijst); toeslagen, correcties, gewiste regels en geannuleerde bestellingen tellen niet.
/// De leverdatum per regel is hier aan te passen. Met Materiaal:Geheugen=true (lokaal testen) blijft een wijziging in het
/// geheugen en wordt er niets geschreven.
/// </summary>
public class Leverplanning
{
    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly Dictionary<int, DateOnly?> _proef = new();

    public Leverplanning(IConfiguration config)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Materiaal:Geheugen");
    }

    public bool Database => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    private static string S(MySqlDataReader r, int i) => r.IsDBNull(i) ? "" : (r.GetValue(i).ToString() ?? "").Trim();
    private static DateOnly? Dag(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(i)));

    /// <summary>De bestelregels van de werkorder, per bestelling bij elkaar. Alleen lezen.</summary>
    public async Task<List<LeverRegel>> RegelsAsync(int werkorderId)
    {
        var uit = new List<LeverRegel>();
        if (!Database) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT i.`Orderitem-id`, o.`Order-id`, COALESCE(o.`Status`, 0), COALESCE(rel.`name`, ''), COALESCE(o.`Description`, ''), o.`Ordered date`, " +
            "       COALESCE(i.`MDE_ID`, 0), COALESCE(NULLIF(TRIM(a.`ArtikelCodeMDE`), ''), i.`Partnumber`, ''), " +
            "       COALESCE(NULLIF(TRIM(i.`Description`), ''), a.`OmschrijvingNL`, ''), COALESCE(i.`Quantity ordered`, 0), " +
            "       COALESCE((SELECT SUM(d.`Quantity delivered`) FROM `OrderItemsDelivered` d WHERE d.`OrderItem-id` = i.`Orderitem-id`), 0), " +
            "       i.`Agreed date of delivery`, " +
            "       (SELECT MAX(d.`Pakbon signed at`) FROM `OrderItemsDelivered` d WHERE d.`OrderItem-id` = i.`Orderitem-id`) " +
            "  FROM `Orderitems` i JOIN `Orders` o ON o.`Order-id` = i.`Order-id` " +
            "  LEFT JOIN `Relations` rel ON rel.`id_supplier` = o.`Supplier` " +
            "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = i.`MDE_ID` " +
            " WHERE COALESCE(NULLIF(i.`Workorder-ID`, 0), o.`Workorder-id`) = @w AND COALESCE(o.`Status`, 0) <> 7 " +
            "   AND COALESCE(i.`Toeslag`, 0) = 0 AND COALESCE(i.`Correction`, 0) = 0 AND (i.`ToBeDeleted` = 0 OR i.`ToBeDeleted` IS NULL) " +
            " ORDER BY o.`Order-id`, i.`Orderitem-id`", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var id = r.GetInt32(0);
            var datum = Dag(r, 11);
            lock (_proef) { if (_proef.TryGetValue(id, out var p)) datum = p; }
            uit.Add(new LeverRegel(id, r.GetInt32(1), Convert.ToInt32(r.GetValue(2)), S(r, 3), S(r, 4), Dag(r, 5),
                Convert.ToInt32(r.GetValue(6)), S(r, 7), S(r, 8), Convert.ToDouble(r.GetValue(9)), Convert.ToDouble(r.GetValue(10)),
                datum, Dag(r, 12)));
        }
        return uit;
    }

    /// <summary>De afgesproken leverdatum van één bestelregel zetten (leeg mag).</summary>
    public async Task ZetLeverdatumAsync(int regelId, DateOnly? datum)
    {
        if (_geheugen) { lock (_proef) _proef[regelId] = datum; return; }
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("UPDATE `Orderitems` SET `Agreed date of delivery` = @d WHERE `Orderitem-id` = @id", cn);
        cmd.Parameters.AddWithValue("@d", (object?)datum?.ToDateTime(TimeOnly.MinValue) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", regelId);
        await cmd.ExecuteNonQueryAsync();
    }
}
