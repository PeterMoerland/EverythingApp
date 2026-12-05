using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een artikel op een werkorder: wat er voor deze werkorder gereserveerd is en wat er nog vrij ligt.</summary>
/// <param name="Gereserveerd">Voor deze werkorder toegezegd uit de voorraad.</param>
/// <param name="Vrij">Wat er nu nog te reserveren is: voorraad (status Nieuw) min alle reserveringen.</param>
public record ReserveringStand(double Gereserveerd, double Vrij)
{
    public static readonly ReserveringStand Niets = new(0, 0);
}

/// <summary>Een reservering van een artikel, met de werkorder in leesbare vorm.</summary>
public record ReserveringRegel(int WerkorderId, string Werkorder, double Aantal, DateTime? Op, string Door);

/// <summary>Een artikel in het magazijn: te reserveren voorraad en wie er wat van gereserveerd heeft.</summary>
public record ArtikelReserveringen(double Voorraad, List<ReserveringRegel> Regels)
{
    public double Gereserveerd => Regels.Sum(r => r.Aantal);
    public double Vrij => Math.Max(0, Voorraad - Gereserveerd);
}

/// <summary>
/// Reserveren uit voorraad voor een werkorder (stap 3 van projectmaterialen, overleg Peter 5-12-2026). Tabel uit
/// Materiaallijst_Reservering_MariaDB.sql. Besluiten: alleen voorraad met status Nieuw is te reserveren; zacht (een
/// waarschuwing bij uitboeken, geen blokkade); nog niet per BV. Wat bij een persoon ligt telt niet als voorraad.
/// </summary>
public interface IMateriaalReserveringRepository
{
    /// <summary>Staat de tabel er (het script gedraaid)?</summary>
    Task<bool> AanwezigAsync();
    /// <summary>Per artikel wat er voor deze werkorder gereserveerd is en wat er vrij ligt.</summary>
    Task<Dictionary<int, ReserveringStand>> StandAsync(int werkorderId, IReadOnlyCollection<int> artikelIds);
    /// <summary>Reserveert hooguit <paramref name="aantal"/> erbij, begrensd op wat vrij is. Geeft wat er werkelijk bij kwam.</summary>
    Task<double> ReserveerAsync(int werkorderId, int artikelId, double aantal, int? door);
    /// <summary>De reservering van dit artikel op deze werkorder weghalen.</summary>
    Task LaatLosAsync(int werkorderId, int artikelId);
    /// <summary>Na uitgeven op de werkorder: de reservering gaat met dat aantal omlaag (niet onder nul).</summary>
    Task VerminderAsync(int werkorderId, int artikelId, double aantal);
    /// <summary>Voor het voorraadscherm: de te reserveren voorraad van een artikel en de reserveringen erop.</summary>
    Task<ArtikelReserveringen> VoorArtikelAsync(int artikelId);
}

public class GeenMateriaalReserveringRepository : IMateriaalReserveringRepository
{
    public Task<bool> AanwezigAsync() => Task.FromResult(false);
    public Task<Dictionary<int, ReserveringStand>> StandAsync(int werkorderId, IReadOnlyCollection<int> artikelIds) => Task.FromResult(new Dictionary<int, ReserveringStand>());
    public Task<double> ReserveerAsync(int werkorderId, int artikelId, double aantal, int? door) => Task.FromResult(0d);
    public Task LaatLosAsync(int werkorderId, int artikelId) => Task.CompletedTask;
    public Task VerminderAsync(int werkorderId, int artikelId, double aantal) => Task.CompletedTask;
    public Task<ArtikelReserveringen> VoorArtikelAsync(int artikelId) => Task.FromResult(new ArtikelReserveringen(0, new()));
}

/// <summary>
/// Lokaal testen zonder te schrijven (Materiaal__Geheugen=true): de reserveringen staan alleen in het geheugen, de
/// voorraad wordt echt gelezen.
/// </summary>
public class GeheugenMateriaalReserveringRepository : IMateriaalReserveringRepository
{
    private readonly MySqlMateriaalReserveringRepository _echt;
    private readonly Dictionary<(int Werkorder, int Artikel), double> _res = new();

    public GeheugenMateriaalReserveringRepository(MySqlMateriaalReserveringRepository echt) => _echt = echt;

    public Task<bool> AanwezigAsync() => Task.FromResult(true);

    private double Totaal(int artikelId) { lock (_res) return _res.Where(k => k.Key.Artikel == artikelId).Sum(k => k.Value); }

    public async Task<Dictionary<int, ReserveringStand>> StandAsync(int werkorderId, IReadOnlyCollection<int> artikelIds)
    {
        var voorraad = await _echt.VoorraadAsync(artikelIds);
        var uit = new Dictionary<int, ReserveringStand>();
        foreach (var a in artikelIds.Distinct())
        {
            double eigen; lock (_res) eigen = _res.GetValueOrDefault((werkorderId, a));
            var vrij = Math.Max(0, voorraad.GetValueOrDefault(a) - Totaal(a));
            if (eigen > 0 || vrij > 0) uit[a] = new ReserveringStand(eigen, vrij);
        }
        return uit;
    }

    public async Task<double> ReserveerAsync(int werkorderId, int artikelId, double aantal, int? door)
    {
        var voorraad = (await _echt.VoorraadAsync(new[] { artikelId })).GetValueOrDefault(artikelId);
        lock (_res)
        {
            var erbij = Math.Min(aantal, Math.Max(0, voorraad - _res.Where(k => k.Key.Artikel == artikelId).Sum(k => k.Value)));
            if (erbij <= 0) return 0;
            _res[(werkorderId, artikelId)] = _res.GetValueOrDefault((werkorderId, artikelId)) + erbij;
            return erbij;
        }
    }

    public Task LaatLosAsync(int werkorderId, int artikelId) { lock (_res) _res.Remove((werkorderId, artikelId)); return Task.CompletedTask; }

    public Task VerminderAsync(int werkorderId, int artikelId, double aantal)
    {
        lock (_res)
        {
            var rest = _res.GetValueOrDefault((werkorderId, artikelId)) - aantal;
            if (rest > 0.0005) _res[(werkorderId, artikelId)] = rest; else _res.Remove((werkorderId, artikelId));
        }
        return Task.CompletedTask;
    }

    public async Task<ArtikelReserveringen> VoorArtikelAsync(int artikelId)
    {
        var voorraad = (await _echt.VoorraadAsync(new[] { artikelId })).GetValueOrDefault(artikelId);
        List<(int Werkorder, double Aantal)> eigen;
        lock (_res) eigen = _res.Where(k => k.Key.Artikel == artikelId).Select(k => (k.Key.Werkorder, k.Value)).ToList();
        var namen = await _echt.WerkorderNamenAsync(eigen.Select(e => e.Werkorder));
        return new ArtikelReserveringen(voorraad, eigen.Select(e =>
            new ReserveringRegel(e.Werkorder, namen.GetValueOrDefault(e.Werkorder, $"werkorder {e.Werkorder}"), e.Aantal, null, "jou (proef)")).ToList());
    }
}

public class MySqlMateriaalReserveringRepository : IMateriaalReserveringRepository
{
    private const int StatusNieuw = 1;
    private const int TypeWerknemer = 20;      // persoonlijke lokaties: wat iemand bij zich heeft is geen voorraad om te reserveren
    private const double Klein = 0.0005;

    private readonly string _cs;
    private bool _aanwezig;
    public MySqlMateriaalReserveringRepository(string connectionString) => _cs = connectionString;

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
            "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'MateriaalReservering'", cn);
        return _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
    }

    private static string Lijst(IEnumerable<int> ids) => string.Join(",", ids.Where(i => i > 0).Distinct().DefaultIfEmpty(0));

    // De te reserveren voorraad: alle mutaties op een plek (zoals Artikelvoorraad), status Nieuw, niet bij een persoon.
    private const string VoorraadSql =
        "SELECT m.`ArtikelID`, SUM(m.`Mutatie`) FROM `VoorraadMutaties` m JOIN `Locations` l ON l.`LocationID` = m.`LocationID` " +
        " WHERE m.`VoorraadStatusID` = " + "1" + " AND COALESCE(l.`LocationTypeID`, 0) <> " + "20" + " AND m.`ArtikelID` IN ({0}) GROUP BY m.`ArtikelID`";

    /// <summary>De te reserveren voorraad per artikel (alleen lezen; ook voor de geheugenmodus).</summary>
    public async Task<Dictionary<int, double>> VoorraadAsync(IEnumerable<int> artikelIds)
    {
        var uit = new Dictionary<int, double>();
        var ids = artikelIds.Where(i => i > 0).Distinct().ToList();
        if (ids.Count == 0) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(string.Format(VoorraadSql, Lijst(ids)), cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var v = r.IsDBNull(1) ? 0 : Math.Round(Convert.ToDouble(r.GetValue(1)), 3);
            if (v > Klein) uit[r.GetInt32(0)] = v;
        }
        return uit;
    }

    private const string WerkorderNaam =
        "CONCAT(COALESCE(p.`Projectnumber`, '?'), '-', RIGHT(CONCAT('00', COALESCE(o.`Werkbonnummer`, 0)), 2), ' ', COALESCE(o.`Werkbonomschrijving`, ''))";

    public async Task<Dictionary<int, string>> WerkorderNamenAsync(IEnumerable<int> werkorderIds)
    {
        var uit = new Dictionary<int, string>();
        var ids = werkorderIds.Where(i => i > 0).Distinct().ToList();
        if (ids.Count == 0) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT o.`Werkbon-id`, " + WerkorderNaam + " FROM `Workorders` o LEFT JOIN `Projects` p ON p.`Project-Id` = o.`Project-id` " +
            " WHERE o.`Werkbon-id` IN (" + Lijst(ids) + ")", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit[Convert.ToInt32(r.GetValue(0))] = (r.IsDBNull(1) ? "" : r.GetString(1)).Trim();
        return uit;
    }

    public async Task<Dictionary<int, ReserveringStand>> StandAsync(int werkorderId, IReadOnlyCollection<int> artikelIds)
    {
        var uit = new Dictionary<int, ReserveringStand>();
        var ids = artikelIds.Where(i => i > 0).Distinct().ToList();
        if (ids.Count == 0 || !await AanwezigAsync()) return uit;
        var voorraad = await VoorraadAsync(ids);
        var eigen = new Dictionary<int, double>();
        var alle = new Dictionary<int, double>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT `ArtikelID`, SUM(`Aantal`), SUM(CASE WHEN `WerkorderID` = @w THEN `Aantal` ELSE 0 END) FROM `MateriaalReservering` " +
            " WHERE `ArtikelID` IN (" + Lijst(ids) + ") GROUP BY `ArtikelID`", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync())
            {
                alle[r.GetInt32(0)] = Convert.ToDouble(r.GetValue(1));
                eigen[r.GetInt32(0)] = Convert.ToDouble(r.GetValue(2));
            }
        foreach (var a in ids)
        {
            var e = eigen.GetValueOrDefault(a);
            var vrij = Math.Max(0, Math.Round(voorraad.GetValueOrDefault(a) - alle.GetValueOrDefault(a), 3));
            if (e > Klein || vrij > Klein) uit[a] = new ReserveringStand(e, vrij);
        }
        return uit;
    }

    public async Task<double> ReserveerAsync(int werkorderId, int artikelId, double aantal, int? door)
    {
        if (aantal <= 0) return 0;
        await using var cn = await OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        // De reserveringen van dit artikel vergrendelen, zodat twee mensen niet tegelijk hetzelfde doosje toezeggen.
        double al;
        await using (var cmd = new MySqlCommand("SELECT COALESCE(SUM(`Aantal`), 0) FROM (SELECT `Aantal` FROM `MateriaalReservering` WHERE `ArtikelID` = @a FOR UPDATE) x", cn, tx))
        {
            cmd.Parameters.AddWithValue("@a", artikelId);
            al = Convert.ToDouble(await cmd.ExecuteScalarAsync());
        }
        double voorraad;
        await using (var cmd = new MySqlCommand(string.Format(VoorraadSql, artikelId), cn, tx))
        await using (var r = await cmd.ExecuteReaderAsync())
            voorraad = await r.ReadAsync() && !r.IsDBNull(1) ? Convert.ToDouble(r.GetValue(1)) : 0;
        var erbij = Math.Round(Math.Min(aantal, Math.Max(0, voorraad - al)), 3);
        if (erbij <= Klein) { await tx.RollbackAsync(); return 0; }
        await using (var cmd = new MySqlCommand(
            "INSERT INTO `MateriaalReservering` (`WerkorderID`, `ArtikelID`, `Aantal`, `GereserveerdDoor`, `GereserveerdOp`) VALUES (@w, @a, @n, @d, NOW()) " +
            "ON DUPLICATE KEY UPDATE `Aantal` = `Aantal` + VALUES(`Aantal`), `GereserveerdDoor` = VALUES(`GereserveerdDoor`), `GereserveerdOp` = NOW()", cn, tx))
        {
            cmd.Parameters.AddWithValue("@w", werkorderId);
            cmd.Parameters.AddWithValue("@a", artikelId);
            cmd.Parameters.AddWithValue("@n", erbij);
            cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return erbij;
    }

    public async Task LaatLosAsync(int werkorderId, int artikelId)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `MateriaalReservering` WHERE `WerkorderID` = @w AND `ArtikelID` = @a", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task VerminderAsync(int werkorderId, int artikelId, double aantal)
    {
        if (aantal <= 0 || !await AanwezigAsync()) return;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `MateriaalReservering` SET `Aantal` = `Aantal` - @n WHERE `WerkorderID` = @w AND `ArtikelID` = @a; " +
            "DELETE FROM `MateriaalReservering` WHERE `WerkorderID` = @w AND `ArtikelID` = @a AND `Aantal` <= 0.0005", cn);
        cmd.Parameters.AddWithValue("@w", werkorderId);
        cmd.Parameters.AddWithValue("@a", artikelId);
        cmd.Parameters.AddWithValue("@n", aantal);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<ArtikelReserveringen> VoorArtikelAsync(int artikelId)
    {
        var voorraad = (await VoorraadAsync(new[] { artikelId })).GetValueOrDefault(artikelId);
        var regels = new List<ReserveringRegel>();
        if (!await AanwezigAsync()) return new ArtikelReserveringen(voorraad, regels);
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT m.`WerkorderID`, " + WerkorderNaam + ", m.`Aantal`, m.`GereserveerdOp`, COALESCE(w.`NaamVoluit`, '') " +
            "  FROM `MateriaalReservering` m " +
            "  LEFT JOIN `Workorders` o ON o.`Werkbon-id` = m.`WerkorderID` " +
            "  LEFT JOIN `Projects` p ON p.`Project-Id` = o.`Project-id` " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = m.`GereserveerdDoor` " +
            " WHERE m.`ArtikelID` = @a AND m.`Aantal` > 0.0005 ORDER BY m.`GereserveerdOp`", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            regels.Add(new ReserveringRegel(r.GetInt32(0), (r.IsDBNull(1) ? "" : r.GetString(1)).Trim(), Convert.ToDouble(r.GetValue(2)),
                                            r.IsDBNull(3) ? null : r.GetDateTime(3), r.GetString(4)));
        return new ArtikelReserveringen(voorraad, regels);
    }
}
