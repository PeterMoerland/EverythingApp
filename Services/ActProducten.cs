using EverythingApp.Models;
using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Een exemplaar dat aan een kaartje hangt (of te koppelen is): het type en het serienummer, bv. "MPR-1 93".</summary>
public record ActProduct(int ProductId, int ProductNameId, string Type, string Serienummer)
{
    public string Tekst => $"{Type} {Serienummer}".Trim();
    public string Code => LabelService.CodeVoor(ProductId);
    public string Adres => $"producten?naam={ProductNameId}&product={ProductId}";
}

/// <summary>Een kaartje van het Activity board, gezien vanaf een exemplaar.</summary>
public record ProductKaartje(int ActiviteitId, string Titel, string Status, int? Prioriteit, int BoardId, DateTime? GeslotenOp)
{
    public bool Open => ActStatus.Groep(Status) != ActStatus.GroepKlaar;
    public string Adres => $"activityboard/{BoardId}?kaart={ActiviteitId}";
}

/// <summary>
/// De koppeling tussen kaartjes van het Activity board en exemplaren (punt van Kees, 15-12-2026): een punt dat bij een
/// robot naar boven komt staat op één plek, het kaartje, en is van beide kanten terug te vinden. Tabel
/// ActivityBoardActProducten (ActivityBoard_Producten_MariaDB.sql). Een gekoppeld kaartje dat niet klaar is telt bij
/// het exemplaar als open TODO; wordt het klaar, dan krijgt elk gekoppeld exemplaar één historieregel
/// (<see cref="BijStatusAsync"/>; GemeldStatus voorkomt dubbele regels).
/// Met ActivityBoard:Geheugen (lokaal testen) blijven de koppelingen in het geheugen en komt er geen historie: de
/// kaartjes bestaan dan niet in de database.
/// </summary>
public class ActProducten
{
    private readonly string? _cs;
    private readonly bool _geheugen;
    private readonly IProductRepository _producten;
    private bool _aanwezig;
    private readonly object _slot = new();
    private readonly List<(int Act, int Product, string Titel, string Status, int BoardId)> _proef = new();

    private static readonly string Klaar = string.Join(", ", ActStatus.Alle.Where(s => s.Groep == ActStatus.GroepKlaar).Select(s => $"'{s.Code}'"));

    public ActProducten(IConfiguration config, IProductRepository producten)
    {
        _cs = config.GetConnectionString("MDE");
        _geheugen = config.GetValue<bool>("ActivityBoard:Geheugen");
        _producten = producten;
    }

    private bool Live => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    /// <summary>Kan er gekoppeld worden? (de tabel staat er, of het is de geheugenmodus)</summary>
    public async Task<bool> AanwezigAsync()
    {
        if (_geheugen) return Live;
        if (_aanwezig || !Live) return _aanwezig;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ActivityBoardActProducten'", cn);
            _aanwezig = Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }
        catch { }
        return _aanwezig;
    }

    private const string ProductKolommen =
        "p.`ProductenID`, COALESCE(p.`ProductNameID`, 0), COALESCE(n.`ProductName`, ''), COALESCE(CAST(p.`SerieNummer` AS CHAR), '')";
    private const string ProductJoin = " `Producten` p LEFT JOIN `ProductNames` n ON n.`ProductNameID` = p.`ProductNameID` ";

    private static ActProduct Lees(MySqlDataReader r, int vanaf = 0)
        => new(r.GetInt32(vanaf), Convert.ToInt32(r.GetValue(vanaf + 1)), r.GetString(vanaf + 2), r.GetString(vanaf + 3));

    private async Task<List<ActProduct>> ProductenAsync(IReadOnlyCollection<int> ids)
    {
        var uit = new List<ActProduct>();
        if (ids.Count == 0 || !Live) return uit;
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand($"SELECT {ProductKolommen} FROM {ProductJoin} WHERE p.`ProductenID` IN ({string.Join(", ", ids)})", cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit.Add(Lees(r));
        return uit.OrderBy(p => p.Type, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.ProductId).ToList();
    }

    /// <summary>De exemplaren per kaartje van een board (voor het label op de kaartjes).</summary>
    public async Task<Dictionary<int, List<ActProduct>>> PerBoardAsync(int boardId)
    {
        var uit = new Dictionary<int, List<ActProduct>>();
        if (!await AanwezigAsync()) return uit;
        if (_geheugen)
        {
            List<(int Act, int Product)> paren;
            lock (_slot) paren = _proef.Where(k => k.BoardId == boardId).Select(k => (k.Act, k.Product)).ToList();
            var info = (await ProductenAsync(paren.Select(p => p.Product).Distinct().ToList())).ToDictionary(p => p.ProductId);
            foreach (var (act, product) in paren)
                if (info.TryGetValue(product, out var p)) { if (!uit.TryGetValue(act, out var l)) uit[act] = l = new(); l.Add(p); }
            return uit;
        }
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            $"SELECT k.`ActiviteitID`, {ProductKolommen} FROM `ActivityBoardActProducten` k " +
            "  JOIN `ActivityBoardActiviteiten` a ON a.`ActiviteitID` = k.`ActiviteitID` " +
            $"  JOIN {ProductJoin} ON p.`ProductenID` = k.`ProductID` WHERE a.`BoardID` = @b ORDER BY n.`ProductName`, p.`SerieNummer`", cn);
        cmd.Parameters.AddWithValue("@b", boardId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var act = r.GetInt32(0);
            if (!uit.TryGetValue(act, out var l)) uit[act] = l = new();
            l.Add(Lees(r, 1));
        }
        return uit;
    }

    /// <summary>De kaartjes van een exemplaar, open eerst en dan de nieuwste. Zonder de naam van het board.</summary>
    public async Task<List<ProductKaartje>> VanProductAsync(int productId)
    {
        var uit = new List<ProductKaartje>();
        if (!await AanwezigAsync()) return uit;
        if (_geheugen)
        {
            lock (_slot) uit = _proef.Where(k => k.Product == productId).Select(k => new ProductKaartje(k.Act, k.Titel, k.Status, null, k.BoardId, null)).ToList();
        }
        else
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT a.`ActiviteitID`, COALESCE(a.`Titel`, ''), COALESCE(a.`Status`, ''), a.`Prioriteit`, a.`BoardID`, a.`GeslotenOp` " +
                "  FROM `ActivityBoardActProducten` k JOIN `ActivityBoardActiviteiten` a ON a.`ActiviteitID` = k.`ActiviteitID` " +
                " WHERE k.`ProductID` = @p", cn);
            cmd.Parameters.AddWithValue("@p", productId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                uit.Add(new ProductKaartje(r.GetInt32(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : Convert.ToInt32(r.GetValue(3)),
                                           r.GetInt32(4), r.IsDBNull(5) ? null : r.GetDateTime(5)));
        }
        return uit.OrderBy(k => !k.Open).ThenByDescending(k => k.ActiviteitId).ToList();
    }

    /// <summary>Per exemplaar van dit type het aantal gekoppelde kaartjes dat nog niet klaar is (telt mee bij de open TODO's).</summary>
    public async Task<Dictionary<int, int>> OpenPerExemplaarAsync(int productNameId)
    {
        var uit = new Dictionary<int, int>();
        if (!await AanwezigAsync()) return uit;
        if (_geheugen)
        {
            List<int> ids;
            lock (_slot) ids = _proef.Where(k => ActStatus.Groep(k.Status) != ActStatus.GroepKlaar).Select(k => k.Product).ToList();
            var vanType = (await ProductenAsync(ids.Distinct().ToList())).Where(p => p.ProductNameId == productNameId).Select(p => p.ProductId).ToHashSet();
            foreach (var id in ids.Where(vanType.Contains)) uit[id] = uit.GetValueOrDefault(id) + 1;
            return uit;
        }
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT k.`ProductID`, COUNT(*) FROM `ActivityBoardActProducten` k " +
            "  JOIN `ActivityBoardActiviteiten` a ON a.`ActiviteitID` = k.`ActiviteitID` " +
            "  JOIN `Producten` p ON p.`ProductenID` = k.`ProductID` " +
            $" WHERE p.`ProductNameID` = @n AND a.`Status` NOT IN ({Klaar}) GROUP BY k.`ProductID`", cn);
        cmd.Parameters.AddWithValue("@n", productNameId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit[r.GetInt32(0)] = Convert.ToInt32(r.GetValue(1));
        return uit;
    }

    /// <summary>
    /// Exemplaren zoeken om te koppelen: de code van het label (PN000123), een serienummer, of (een deel van) het type
    /// met eventueel het serienummer erachter ("MPR-1 93"). Gewiste exemplaren doen niet mee.
    /// </summary>
    public async Task<List<ActProduct>> ZoekAsync(string zoek, int max = 12)
    {
        var uit = new List<ActProduct>();
        zoek = (zoek ?? "").Trim();
        if (zoek.Length == 0 || !Live) return uit;
        await using var cn = await OpenAsync();
        string waar;
        await using var cmd = new MySqlCommand { Connection = cn };
        if (zoek.StartsWith("PN", StringComparison.OrdinalIgnoreCase) && int.TryParse(zoek[2..], out var pn))
        {
            waar = "p.`ProductenID` = @id";
            cmd.Parameters.AddWithValue("@id", pn);
        }
        else if (int.TryParse(zoek, out var serie))
        {
            waar = "p.`SerieNummer` = @s";
            cmd.Parameters.AddWithValue("@s", serie);
        }
        else
        {
            waar = "CONCAT(COALESCE(n.`ProductName`, ''), ' ', COALESCE(CAST(p.`SerieNummer` AS CHAR), '')) LIKE @z";
            cmd.Parameters.AddWithValue("@z", "%" + string.Join("%", zoek.Split(' ', StringSplitOptions.RemoveEmptyEntries)) + "%");
        }
        cmd.CommandText = $"SELECT {ProductKolommen} FROM {ProductJoin} WHERE COALESCE(p.`isDeleted`, 0) = 0 AND {waar} " +
                          $" ORDER BY p.`ProductenID` DESC LIMIT {Math.Clamp(max, 1, 50)}";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) uit.Add(Lees(r));
        return uit;
    }

    /// <summary>
    /// Een exemplaar aan een kaartje hangen; bestaat de koppeling al, dan gebeurt er niets. Titel, status en board
    /// zijn alleen nodig in de geheugenmodus (daar staat het kaartje niet in de database).
    /// </summary>
    public async Task KoppelAsync(int activiteitId, int productId, int? door, string titel = "", string status = "", int boardId = 0)
    {
        if (!await AanwezigAsync()) throw new InvalidOperationException("Voer eerst het script ActivityBoard_Producten_MariaDB.sql uit.");
        if (_geheugen)
        {
            lock (_slot) if (!_proef.Any(k => k.Act == activiteitId && k.Product == productId)) _proef.Add((activiteitId, productId, titel, status, boardId));
            return;
        }
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "INSERT IGNORE INTO `ActivityBoardActProducten` (`ActiviteitID`, `ProductID`, `GekoppeldDoor`) VALUES (@a, @p, @d)", cn);
        cmd.Parameters.AddWithValue("@a", activiteitId);
        cmd.Parameters.AddWithValue("@p", productId);
        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task OntkoppelAsync(int activiteitId, int productId)
    {
        if (!await AanwezigAsync()) return;
        if (_geheugen) { lock (_slot) _proef.RemoveAll(k => k.Act == activiteitId && k.Product == productId); return; }
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `ActivityBoardActProducten` WHERE `ActiviteitID` = @a AND `ProductID` = @p", cn);
        cmd.Parameters.AddWithValue("@a", activiteitId);
        cmd.Parameters.AddWithValue("@p", productId);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Na een statuswijziging van een kaartje. Is het nu klaar (opgelost, wordt niet opgelost, geannuleerd), dan krijgt
    /// elk gekoppeld exemplaar één regel in zijn historie; voor dezelfde status niet nog eens. Gaat het kaartje weer
    /// open, dan wordt dat onthouden zodat een volgende keer klaar opnieuw een regel geeft. Een fout hier mag de
    /// statuswijziging zelf niet tegenhouden: de aanroeper vangt hem op.
    /// </summary>
    public async Task BijStatusAsync(int activiteitId, string titel, string status, int? door)
    {
        if (!await AanwezigAsync()) return;
        if (_geheugen)
        {
            lock (_slot)
                for (var i = 0; i < _proef.Count; i++)
                    if (_proef[i].Act == activiteitId) _proef[i] = (_proef[i].Act, _proef[i].Product, titel, status, _proef[i].BoardId);
            return;                                           // geen historie: lokaal testen schrijft niet in de database
        }
        var klaar = ActStatus.Groep(status) == ActStatus.GroepKlaar;
        var teMelden = new List<int>();
        await using (var cn = await OpenAsync())
        {
            if (klaar)
            {
                await using var cmd = new MySqlCommand(
                    "SELECT `ProductID` FROM `ActivityBoardActProducten` WHERE `ActiviteitID` = @a AND (`GemeldStatus` IS NULL OR `GemeldStatus` <> @s)", cn);
                cmd.Parameters.AddWithValue("@a", activiteitId);
                cmd.Parameters.AddWithValue("@s", status);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) teMelden.Add(r.GetInt32(0));
            }
            await using var zet = new MySqlCommand("UPDATE `ActivityBoardActProducten` SET `GemeldStatus` = @s WHERE `ActiviteitID` = @a", cn);
            zet.Parameters.AddWithValue("@a", activiteitId);
            zet.Parameters.AddWithValue("@s", klaar ? status : DBNull.Value);
            await zet.ExecuteNonQueryAsync();
        }
        if (teMelden.Count == 0) return;
        bool? uitkomst = status == ActStatus.Opgelost ? true : status == ActStatus.NietOpgelost ? false : null;
        var tekst = $"Kaartje #{activiteitId} {ActStatus.Naam(status).ToLowerInvariant()}: {titel}";
        if (tekst.Length > 250) tekst = tekst[..250];
        foreach (var productId in teMelden)
            await _producten.VoegHistorieToeAsync(productId, tekst, null, door, uitkomst);
    }
}
