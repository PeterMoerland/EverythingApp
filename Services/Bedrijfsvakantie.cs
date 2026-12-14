using System.Collections.Concurrent;
using System.Globalization;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een vakantieperiode van het bedrijf; Tot is de laatste dag (telt mee).</summary>
public record Vakantieperiode(string Naam, DateTime Van, DateTime Tot);

/// <summary>
/// De vaste vakantieperiodes van het bedrijf (punt van Freek, 14-12-2026): in de Planning staan ze als een lichtrode
/// band. Per jaar in te geven bij Beheer ▸ Bedrijfsvakantie (wens Peter), tabel Bedrijfsvakanties
/// (Bedrijfsvakantie_MariaDB.sql). Is er voor een jaar niets ingevuld, of staat de tabel er nog niet, dan geldt de
/// standaard: week 30 t/m 33 en 25 december t/m 1 januari. Een periode hoort bij het jaar waarin hij begint.
/// Met Planbord:Geheugen (lokaal testen) blijft alles in het geheugen.
/// </summary>
public class Bedrijfsvakantie
{
    private readonly string? _cs;
    private readonly bool _geheugen;
    private bool _aanwezig;
    /// <summary>De eigen periodes per jaar; null = nog niet gelezen (of na een wijziging opnieuw lezen).</summary>
    private Dictionary<int, List<Vakantieperiode>>? _eigen;
    private readonly ConcurrentDictionary<int, List<Vakantieperiode>> _proef = new();      // geheugenmodus

    public Bedrijfsvakantie(IConfiguration config)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("Planbord:Geheugen");
    }

    private bool Live => !_geheugen && !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    /// <summary>Kunnen er eigen periodes bewaard worden? (de tabel staat er, of het is de geheugenmodus)</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen || _aanwezig) return true;
        if (!Live) return false;
        try
        {
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Bedrijfsvakanties'", cn);
            _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
        catch { }
        return _aanwezig;
    }

    /// <summary>De standaard voor een jaar: week 30 t/m 33 (maandag t/m zondag) en 25 december t/m 1 januari.</summary>
    public static List<Vakantieperiode> Standaard(int jaar) => new()
    {
        new("Zomervakantie", ISOWeek.ToDateTime(jaar, 30, DayOfWeek.Monday), ISOWeek.ToDateTime(jaar, 33, DayOfWeek.Sunday)),
        new("Kerstvakantie", new DateTime(jaar, 12, 25), new DateTime(jaar + 1, 1, 1)),
    };

    /// <summary>De periodes van een jaar; Eigen = voor dit jaar ingevuld (anders de standaard).</summary>
    public async Task<(List<Vakantieperiode> Periodes, bool Eigen)> JaarAsync(int jaar)
    {
        if (_geheugen) return _proef.TryGetValue(jaar, out var p) ? (p, true) : (Standaard(jaar), false);
        var eigen = await EigenAsync();
        return eigen.TryGetValue(jaar, out var lijst) && lijst.Count > 0 ? (lijst, true) : (Standaard(jaar), false);
    }

    /// <summary>De hele tabel in één keer (een paar regels per jaar), onthouden tot er iets bewaard wordt.</summary>
    private async Task<Dictionary<int, List<Vakantieperiode>>> EigenAsync()
    {
        if (_eigen is { } al) return al;
        var uit = new Dictionary<int, List<Vakantieperiode>>();
        if (!await AanwezigAsync()) return uit;              // niet onthouden: de tabel kan er later wel staan
        try
        {
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using var cmd = new MySqlCommand("SELECT `Jaar`, `Naam`, `Van`, `Tot` FROM `Bedrijfsvakanties` ORDER BY `Van`", cn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var jaar = r.GetInt32(0);
                if (!uit.TryGetValue(jaar, out var lijst)) uit[jaar] = lijst = new();
                lijst.Add(new Vakantieperiode(r.GetString(1), r.GetDateTime(2).Date, r.GetDateTime(3).Date));
            }
        }
        catch { return new(); }                              // niet onthouden: een volgende keer opnieuw proberen
        return _eigen = uit;
    }

    /// <summary>Alle periodes die het tijdvak van..tot raken (voor de Planning).</summary>
    public async Task<List<Vakantieperiode>> TussenAsync(DateTime van, DateTime tot)
    {
        var uit = new List<Vakantieperiode>();
        for (var jaar = van.Year - 1; jaar <= tot.Year; jaar++)       // een jaar eerder: de kerstvakantie loopt door in januari
            uit.AddRange((await JaarAsync(jaar)).Periodes.Where(p => p.Tot >= van.Date && p.Van <= tot.Date));
        return uit.OrderBy(p => p.Van).ToList();
    }

    /// <summary>De periodes van een jaar vervangen; een lege lijst = terug naar de standaard.</summary>
    public async Task BewaarAsync(int jaar, IReadOnlyList<Vakantieperiode> periodes)
    {
        foreach (var p in periodes)
        {
            if (p.Tot < p.Van) throw new InvalidOperationException($"Bij \"{p.Naam}\" ligt de laatste dag voor de eerste.");
            if (p.Van.Year != jaar) throw new InvalidOperationException($"\"{p.Naam}\" begint niet in {jaar}; een periode hoort bij het jaar waarin hij begint.");
        }
        var lijst = periodes.Select(p => new Vakantieperiode(Kort(p.Naam.Trim(), 60), p.Van.Date, p.Tot.Date)).OrderBy(p => p.Van).ToList();
        if (_geheugen)
        {
            if (lijst.Count > 0) _proef[jaar] = lijst; else _proef.TryRemove(jaar, out _);
            try { Gewijzigd?.Invoke(); } catch { }
            return;
        }
        if (!await AanwezigAsync()) throw new InvalidOperationException("Voer eerst het script Bedrijfsvakantie_MariaDB.sql uit.");
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        await using (var weg = new MySqlCommand("DELETE FROM `Bedrijfsvakanties` WHERE `Jaar` = @j", cn, tx))
        {
            weg.Parameters.AddWithValue("@j", jaar);
            await weg.ExecuteNonQueryAsync();
        }
        foreach (var p in lijst)
        {
            await using var cmd = new MySqlCommand("INSERT INTO `Bedrijfsvakanties` (`Jaar`, `Naam`, `Van`, `Tot`) VALUES (@j, @n, @v, @t)", cn, tx);
            cmd.Parameters.AddWithValue("@j", jaar);
            cmd.Parameters.AddWithValue("@n", p.Naam);
            cmd.Parameters.AddWithValue("@v", p.Van);
            cmd.Parameters.AddWithValue("@t", p.Tot);
            await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        _eigen = null;
        try { Gewijzigd?.Invoke(); } catch { }
    }

    /// <summary>Er is iets bewaard: open schermen (de Planning) lezen opnieuw.</summary>
    public event Action? Gewijzigd;

    private static string Kort(string s, int max) => s.Length <= max ? s : s[..max];
}
