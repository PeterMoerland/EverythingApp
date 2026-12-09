using MySqlConnector;
using EverythingApp.Models;

namespace EverythingApp.Services;

/// <summary>Waar filteren we op: bij, af of allebei.</summary>
public enum BijAf { Beide, Bij, Af }

/// <summary>Filter op gekoppelde facturen (wens gebruiker 11-11-2026): alle transacties, alleen zonder of alleen met factuur.</summary>
public enum KoppelFilter { Alle, Zonder, Met }

/// <summary>De uitkomst van een import: wat is er met de regels gebeurd.</summary>
public record BankImportResultaat(int Verwerkt, int Toegevoegd, int AlAanwezig, List<string> Fouten)
{
    public bool Gelukt => Fouten.Count == 0;
}

/// <summary>
/// Een factuur die aan een banktransactie gekoppeld is (banktransacties_facturen_crossref): inkomend (FacturenInkomend)
/// of uitgaand (Invoices). Bedrag incl. btw.
/// </summary>
public record GekoppeldeFactuur(bool Verkoop, int FactuurId, string Nummer, string Relatie, DateOnly? Datum, decimal Bedrag, bool Betaald);

/// <summary>
/// Een factuur die bij een banktransactie zou kunnen horen (handmatig koppelen, wens gebruiker 11-11-2026).
/// NummerInTekst = het factuurnummer staat in de omschrijving of het betalingskenmerk; BedragGelijk = zelfde bedrag
/// (zonder teken); IbanGelijk = de tegenrekening is het IBAN van de relatie; Elders = aan zoveel andere transacties gekoppeld.
/// </summary>
public record FactuurKandidaat(bool Verkoop, int FactuurId, string Nummer, string Relatie, DateOnly? Datum, decimal Bedrag,
                               bool Betaald, string Omschrijving, int Elders, bool NummerInTekst, bool BedragGelijk, bool IbanGelijk,
                               int? Dagen = null)
{
    // Datum in de beoordeling (wens gebruiker 11-11-2026). Dagen = transactiedatum min factuurdatum: een betaling komt na de
    // factuur, hoogstens een week ervoor (vooruitbetaling, proforma) en meestal binnen een paar maanden.
    public const int DagenVoor = 7, DagenNa = 120;
    /// <summary>De factuurdatum past bij de betaling: hoogstens 7 dagen erna, hoogstens 120 dagen ervoor.</summary>
    public bool DatumPast => Dagen is int d && d >= -DagenVoor && d <= DagenNa;
    /// <summary>De factuur is van ruim na de betaling: dan nooit een zeker voorstel.</summary>
    public bool NaBetaling => Dagen is int d && d < -DagenVoor;
    /// <summary>De factuur was al ruim voor de betaling (late betaler, of een oude factuur met hetzelfde bedrag).</summary>
    public bool Oud => Dagen is int d && d > DagenNa;
}

public interface IBankRepository
{
    bool Beschikbaar { get; }

    /// <summary>
    /// De rekeningen waar deze werknemer bij mag, volgens BankRekeningRechten.
    /// Zonder recht krijg je niets te zien — bankgegevens zijn niet voor iedereen.
    /// </summary>
    Task<List<Bankrekening>> GetRekeningenAsync(int? werknemerId);

    Task<List<Banktransactie>> ZoekAsync(IEnumerable<string> rekeningen, DateOnly van, DateOnly tot,
                                         string? zoek, BijAf bijAf, int? pasnummer, int max,
                                         KoppelFilter koppel = KoppelFilter.Alle);

    Task<BankTotalen> GetTotalenAsync(IEnumerable<string> alleRekeningen, IEnumerable<string> gekozen,
                                      DateOnly van, DateOnly tot, string? zoek, BijAf bijAf, int? pasnummer,
                                      KoppelFilter koppel = KoppelFilter.Alle);

    Task<BanktransactieDetail?> GetDetailAsync(int id);
    /// <summary>De facturen die aan deze transactie gekoppeld zijn (inkomend en uitgaand).</summary>
    Task<List<GekoppeldeFactuur>> GekoppeldeFacturenAsync(int transactieId);

    /// <summary>
    /// Facturen om aan de transactie te koppelen (nog niet gekoppeld aan deze transactie). Zonder zoektekst: de nummers
    /// uit omschrijving/betalingskenmerk en het zelfde bedrag; met zoektekst: elk woord in nummer, relatie, omschrijving
    /// of als bedrag. Beste treffers eerst.
    /// </summary>
    Task<List<FactuurKandidaat>> FactuurKandidatenAsync(int transactieId, bool verkoop, string? zoek, int max);
    /// <summary>
    /// Koppeling leggen (banktransacties_facturen_crossref); dubbel kan niet. De tegenrekening komt bij de bekende
    /// rekeningen van de relatie van de factuur (RelatieIbans), als die tabel er is.
    /// </summary>
    Task KoppelFactuurAsync(int transactieId, bool verkoop, int factuurId, int? door = null);
    /// <summary>Bestaat de lijst met bankrekeningen (RelatieRekeningen_MariaDB.sql: BIC, omschrijving, standaard)?</summary>
    Task<bool> RekeningLijstAsync();
    /// <summary>De rekeningen van een relatie, standaard eerst (leeg zonder de tabel).</summary>
    Task<List<RelatieIban>> RelatieIbansAsync(int relatieId);
    /// <summary>
    /// Rekening toevoegen (id 0) of wijzigen. IBAN moet kloppen (controlegetal); BIC leeg = afgeleid uit een NL-IBAN.
    /// De eerste rekening wordt de standaard; de standaard staat ook in Relations.IBAN/BIC. Null = gelukt, anders de reden.
    /// </summary>
    Task<string?> BewaarRelatieRekeningAsync(int relatieId, int id, string iban, string bic, string omschrijving, int? door);
    /// <summary>Deze rekening wordt de standaard (en komt in Relations.IBAN/BIC).</summary>
    Task<string?> MaakStandaardRekeningAsync(int relatieId, int id, int? door);
    /// <summary>Rekening weghalen; de standaard alleen als het de enige is (dan worden Relations.IBAN/BIC leeg).</summary>
    Task<string?> VerwijderRelatieIbanAsync(int id);
    /// <summary>De IBAN/BIC uit Relations (buiten de lijst om gewijzigd, bijvoorbeeld in Access) als standaard in de lijst zetten.</summary>
    Task NeemRelatieRekeningOverAsync(int relatieId, int? door);
    /// <summary>Koppeling weghalen; null = gelukt, anders de reden waarom niet (hoort bij een geregistreerde betaling).</summary>
    Task<string?> OntkoppelFactuurAsync(int transactieId, bool verkoop, int factuurId);
    Task ZetOpmerkingAsync(int id, string? opmerking);

    /// <summary>Paskaartnummers die in de transacties voorkomen, voor het filter.</summary>
    Task<List<int>> GetPasnummersAsync(IEnumerable<string> rekeningen);

    /// <summary>
    /// Leest een CSV-export van de Rabobank in. Regels die er al staan worden
    /// overgeslagen (op volgnummer; de spaarrekening heeft er geen en gaat op
    /// saldo, bedrag en datum) — dubbel importeren kan dus geen kwaad.
    /// </summary>
    /// <param name="voortgang">Na elke regel: (verwerkt, totaal) — voor de voortgangsbalk.</param>
    Task<BankImportResultaat> ImporteerAsync(string csv, int? doorWerknemerId, Action<int, int>? voortgang = null);

    /// <summary>
    /// Zet regels uit de Rabobank-API in banktransacties. Een regel bestaat al als het
    /// volgnummer op die rekening er staat, óf als rekening, datum, bedrag en saldo
    /// gelijk zijn — dat vangt ook de regels die eerder uit een CSV kwamen, voor het geval
    /// de API anders nummert. Met <paramref name="alleenKijken"/> wordt er niets
    /// weggeschreven en telt 'Toegevoegd' wat er toegevoegd zou worden.
    /// </summary>
    Task<BankImportResultaat> VoegApiRegelsToeAsync(IReadOnlyList<BankRegel> regels, bool alleenKijken);

    // ---- beheer (Access-formulier Bankrekeningen) ----

    /// <summary>Alle rekeningen met BV, aantallen en wie ze mag zien.</summary>
    Task<List<BankrekeningBeheer>> BeheerLijstAsync();

    /// <summary>Bestaan Bankrekeningen.Soort en AfgerekendVia (Bankrekeningen_Creditcard_MariaDB.sql)?</summary>
    Task<bool> SoortKolomAsync();

    /// <summary>De BV's die een rekening kunnen hebben (Relations.Werkmaatschappij).</summary>
    Task<List<(int Id, string Naam)>> WerkmaatschappijenAsync();

    /// <summary>Nieuw (Id 0) of bijwerken; geeft het id terug.</summary>
    Task<int> BewaarRekeningAsync(BankrekeningBeheer rekening);

    /// <summary>Wist de rekening met zijn rechten; alleen als er niets anders aan hangt.</summary>
    Task WisRekeningAsync(int id);

    /// <summary>Werknemer mag de rekening zien (aan) of niet meer (uit).</summary>
    Task ZetRechtAsync(int rekeningId, int werknemerId, bool aan);
}

/// <summary>Doet niets — demo-modus zonder live database.</summary>
public class GeenBankRepository : IBankRepository
{
    public bool Beschikbaar => false;
    public Task<List<Bankrekening>> GetRekeningenAsync(int? werknemerId)
        => Task.FromResult(new List<Bankrekening>());
    public Task<List<Banktransactie>> ZoekAsync(IEnumerable<string> rekeningen, DateOnly van, DateOnly tot,
                                                string? zoek, BijAf bijAf, int? pasnummer, int max,
                                                KoppelFilter koppel = KoppelFilter.Alle)
        => Task.FromResult(new List<Banktransactie>());
    public Task<BankTotalen> GetTotalenAsync(IEnumerable<string> alleRekeningen, IEnumerable<string> gekozen,
                                             DateOnly van, DateOnly tot, string? zoek, BijAf bijAf, int? pasnummer,
                                             KoppelFilter koppel = KoppelFilter.Alle)
        => Task.FromResult(new BankTotalen(0, 0, null, null, null));
    public Task<BanktransactieDetail?> GetDetailAsync(int id) => Task.FromResult<BanktransactieDetail?>(null);
    public Task<List<GekoppeldeFactuur>> GekoppeldeFacturenAsync(int transactieId) => Task.FromResult(new List<GekoppeldeFactuur>());
    public Task<List<FactuurKandidaat>> FactuurKandidatenAsync(int transactieId, bool verkoop, string? zoek, int max) => Task.FromResult(new List<FactuurKandidaat>());
    public Task KoppelFactuurAsync(int transactieId, bool verkoop, int factuurId, int? door = null) => Task.CompletedTask;
    public Task<bool> RekeningLijstAsync() => Task.FromResult(false);
    public Task<List<RelatieIban>> RelatieIbansAsync(int relatieId) => Task.FromResult(new List<RelatieIban>());
    public Task<string?> BewaarRelatieRekeningAsync(int relatieId, int id, string iban, string bic, string omschrijving, int? door)
        => Task.FromResult<string?>("Geen live database.");
    public Task<string?> MaakStandaardRekeningAsync(int relatieId, int id, int? door) => Task.FromResult<string?>("Geen live database.");
    public Task<string?> VerwijderRelatieIbanAsync(int id) => Task.FromResult<string?>("Geen live database.");
    public Task NeemRelatieRekeningOverAsync(int relatieId, int? door) => Task.CompletedTask;
    public Task<string?> OntkoppelFactuurAsync(int transactieId, bool verkoop, int factuurId) => Task.FromResult<string?>("Geen live database.");
    public Task ZetOpmerkingAsync(int id, string? opmerking) => Task.CompletedTask;
    public Task<List<int>> GetPasnummersAsync(IEnumerable<string> rekeningen) => Task.FromResult(new List<int>());
    public Task<BankImportResultaat> ImporteerAsync(string csv, int? doorWerknemerId, Action<int, int>? voortgang = null)
        => Task.FromResult(new BankImportResultaat(0, 0, 0, new List<string> { "Geen live database." }));
    public Task<BankImportResultaat> VoegApiRegelsToeAsync(IReadOnlyList<BankRegel> regels, bool alleenKijken)
        => Task.FromResult(new BankImportResultaat(regels.Count, 0, 0, new List<string> { "Geen live database." }));
    public Task<List<BankrekeningBeheer>> BeheerLijstAsync() => Task.FromResult(new List<BankrekeningBeheer>());
    public Task<bool> SoortKolomAsync() => Task.FromResult(false);
    public Task<List<(int Id, string Naam)>> WerkmaatschappijenAsync() => Task.FromResult(new List<(int, string)>());
    public Task<int> BewaarRekeningAsync(BankrekeningBeheer rekening) => Task.FromResult(0);
    public Task WisRekeningAsync(int id) => Task.CompletedTask;
    public Task ZetRechtAsync(int rekeningId, int werknemerId, bool aan) => Task.CompletedTask;
}

/// <summary>Banktransacties uit banktransacties, Bankrekeningen en BankRekeningRechten.</summary>
public class MySqlBankRepository : IBankRepository
{
    private readonly string _cs;

    public MySqlBankRepository(string connectionString) => _cs = connectionString;

    public bool Beschikbaar => true;

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    // ============================================================
    //  Rekeningen en rechten
    // ============================================================
    public async Task<List<Bankrekening>> GetRekeningenAsync(int? werknemerId)
    {
        var lijst = new List<Bankrekening>();
        if (werknemerId is null) return lijst;      // niet gekoppeld = geen bankgegevens

        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT b.`Bankrekeningen_id`, b.`Rekeningnummer`, " +
            "       COALESCE(b.`OmschrijvingRekening`, ''), b.`BVid`, COALESCE(NULLIF(bv.`Afkorting`, ''), bv.`name`, '') " +
            "  FROM `Bankrekeningen` b " +
            "  JOIN `BankRekeningRechten` r ON r.`BankrekeningID` = b.`Bankrekeningen_id` " +
            "  LEFT JOIN `Relations` bv ON bv.`id_supplier` = b.`BVid` " +
            " WHERE r.`WerknemerID` = @wn " +
            " ORDER BY b.`OmschrijvingRekening`, b.`Rekeningnummer`", cn);
        cmd.Parameters.AddWithValue("@wn", werknemerId.Value);

        await using var r2 = await cmd.ExecuteReaderAsync();
        while (await r2.ReadAsync())
            lijst.Add(new Bankrekening(
                r2.GetInt32(0),
                r2.IsDBNull(1) ? "" : r2.GetString(1),
                r2.IsDBNull(2) ? "" : r2.GetString(2),
                r2.IsDBNull(3) ? null : r2.GetInt32(3),
                r2.IsDBNull(4) ? "" : r2.GetString(4)));

        return lijst;
    }

    // ============================================================
    //  Zoeken
    // ============================================================

    /// <summary>
    /// Eén plek voor de voorwaarden, gebruikt door de lijst én de totalen. De
    /// rekeningen komen altijd uit de rechtencontrole, nooit uit het scherm.
    /// </summary>
    private static string Voorwaarden(List<string> rekeningen, string? zoek, BijAf bijAf, int? pasnummer,
                                      KoppelFilter koppel = KoppelFilter.Alle)
    {
        var delen = new List<string> { "t.`Datum` >= @van", "t.`Datum` < @tot" };

        if (rekeningen.Count == 0) delen.Add("1 = 0");      // geen recht, dus geen regels
        else delen.Add("t.`Rekening` IN (" +
                       string.Join(",", rekeningen.Select((_, i) => "@r" + i)) + ")");

        if (!string.IsNullOrWhiteSpace(zoek))
            delen.Add("(t.`Omschrijving` LIKE @z OR t.`Tenaamstelling` LIKE @z " +
                      " OR t.`NaamTegenpartij` LIKE @z OR t.`Tegenrekening` LIKE @z " +
                      " OR t.`Opmerking` LIKE @z)");

        if (bijAf == BijAf.Bij) delen.Add("t.`Bedrag` > 0");
        if (bijAf == BijAf.Af) delen.Add("t.`Bedrag` < 0");
        if (pasnummer is not null) delen.Add("t.`Pasnummer` = @pas");

        // zelfde telling als de kolom Facturen: alleen regels met een inkomende of uitgaande factuur
        if (koppel != KoppelFilter.Alle)
            delen.Add((koppel == KoppelFilter.Zonder ? "NOT " : "") +
                      "EXISTS (SELECT 1 FROM `banktransacties_facturen_crossref` x " +
                      " WHERE x.`Banktransacties-id` = t.`BankTransacties_ID` " +
                      "   AND (x.`Factureninkomend-id` IS NOT NULL OR x.`Facturenuitgaand-id` IS NOT NULL))");

        return "WHERE " + string.Join(" AND ", delen);
    }

    private static void Vul(MySqlCommand cmd, List<string> rekeningen, DateOnly van, DateOnly tot,
                            string? zoek, int? pasnummer)
    {
        cmd.Parameters.AddWithValue("@van", van.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("@tot", tot.AddDays(1).ToDateTime(TimeOnly.MinValue));

        for (var i = 0; i < rekeningen.Count; i++)
            cmd.Parameters.AddWithValue("@r" + i, rekeningen[i]);

        if (!string.IsNullOrWhiteSpace(zoek)) cmd.Parameters.AddWithValue("@z", "%" + zoek.Trim() + "%");
        if (pasnummer is not null) cmd.Parameters.AddWithValue("@pas", pasnummer.Value);
    }

    public async Task<List<Banktransactie>> ZoekAsync(IEnumerable<string> rekeningen, DateOnly van, DateOnly tot,
                                                      string? zoek, BijAf bijAf, int? pasnummer, int max,
                                                      KoppelFilter koppel = KoppelFilter.Alle)
    {
        var lijst = new List<Banktransactie>();
        var toegestaan = rekeningen.ToList();

        await using var cn = await OpenAsync();
        var grootboek = await GrootboekKoppeling.AanwezigAsync(cn);
        await using var cmd = new MySqlCommand(
            "SELECT t.`BankTransacties_ID`, t.`Rekening`, t.`Datum`, t.`Bedrag`, " +
            "       COALESCE(t.`Tegenrekening`, ''), COALESCE(NULLIF(t.`NaamTegenpartij`, ''), t.`Tenaamstelling`, ''), " +
            "       COALESCE(t.`Omschrijving`, ''), COALESCE(t.`Opmerking`, ''), t.`Pasnummer`, COALESCE(xc.`n`, 0), " +
            (grootboek ? "t.`GrootboekID`, COALESCE(gb.`Code`, ''), COALESCE(gb.`Naam`, ''), " : "NULL, '', '', ") +
            "       COALESCE(NULLIF(t.`Munt`, ''), 'EUR') " +
            "  FROM `banktransacties` t " +
            (grootboek ? "  LEFT JOIN `Grootboekrekeningen` gb ON gb.`GrootboekID` = t.`GrootboekID` " : "") +
            // aantal gekoppelde facturen: één keer tellen (de koppeltabel heeft ~16.000 regels), niet per transactie
            "  LEFT JOIN (SELECT `Banktransacties-id` AS `b`, COUNT(*) AS `n` FROM `banktransacties_facturen_crossref` " +
            "              WHERE `Factureninkomend-id` IS NOT NULL OR `Facturenuitgaand-id` IS NOT NULL GROUP BY `Banktransacties-id`) xc " +
            "         ON xc.`b` = t.`BankTransacties_ID` " +
            $" {Voorwaarden(toegestaan, zoek, bijAf, pasnummer, koppel)} " +
            $" ORDER BY t.`Datum` DESC, t.`BankTransacties_ID` DESC LIMIT {Math.Clamp(max, 1, 2000)}", cn);
        Vul(cmd, toegestaan, van, tot, zoek, pasnummer);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            string S(int i) => r.IsDBNull(i) ? "" : r.GetValue(i).ToString() ?? "";
            lijst.Add(new Banktransactie
            {
                Id = r.GetInt32(0),
                Rekening = S(1),
                Datum = r.IsDBNull(2) ? null : Convert.ToDateTime(r.GetValue(2)),
                Bedrag = r.IsDBNull(3) ? 0 : Convert.ToDecimal(r.GetValue(3)),
                Tegenrekening = S(4),
                Tenaamstelling = S(5),
                Omschrijving = S(6),
                Opmerking = S(7),
                Pasnummer = r.IsDBNull(8) ? null : Convert.ToInt32(r.GetValue(8)),
                Facturen = r.IsDBNull(9) ? 0 : Convert.ToInt32(r.GetValue(9)),
                GrootboekId = r.IsDBNull(10) ? null : Convert.ToInt32(r.GetValue(10)),
                Grootboek = S(11),
                GrootboekNaam = S(12),
                Munt = S(13).Trim().ToUpperInvariant(),
            });
        }
        return lijst;
    }

    /// <summary>
    /// Totaal en aantal van de selectie, plus de actuele saldo's. Het saldo komt uit
    /// 'Saldo na trn' van de nieuwste transactie per rekening — dat is wat de bank
    /// als laatste doorgaf.
    /// </summary>
    public async Task<BankTotalen> GetTotalenAsync(IEnumerable<string> alleRekeningen, IEnumerable<string> gekozen,
                                                   DateOnly van, DateOnly tot, string? zoek, BijAf bijAf,
                                                   int? pasnummer, KoppelFilter koppel = KoppelFilter.Alle)
    {
        var toegestaan = gekozen.ToList();
        var alles = alleRekeningen.ToList();

        decimal totaal = 0;
        var aantal = 0;
        DateTime? laatste = null;

        await using var cn = await OpenAsync();

        await using (var cmd = new MySqlCommand(
            "SELECT COALESCE(SUM(t.`Bedrag`), 0), COUNT(*), MAX(t.`Datum`) " +
            "  FROM `banktransacties` t " +
            $" {Voorwaarden(toegestaan, zoek, bijAf, pasnummer, koppel)}", cn))
        {
            Vul(cmd, toegestaan, van, tot, zoek, pasnummer);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                totaal = r.IsDBNull(0) ? 0 : Convert.ToDecimal(r.GetValue(0));
                aantal = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1));
                laatste = r.IsDBNull(2) ? null : Convert.ToDateTime(r.GetValue(2));
            }
        }

        var saldoGekozen = await SaldoAsync(cn, toegestaan);
        var saldoAlles = await SaldoAsync(cn, alles);

        return new BankTotalen(totaal, aantal, saldoGekozen, saldoAlles, laatste);
    }

    /// <summary>Som van het laatst bekende saldo per rekening.</summary>
    private static async Task<decimal?> SaldoAsync(MySqlConnection cn, List<string> rekeningen)
    {
        if (rekeningen.Count == 0) return null;

        var namen = string.Join(",", rekeningen.Select((_, i) => "@s" + i));
        await using var cmd = new MySqlCommand(
            "SELECT SUM(laatste.`Saldo na trn`) FROM (" +
            "   SELECT t.`Rekening`, t.`Saldo na trn` " +
            "     FROM `banktransacties` t " +
            "     JOIN (SELECT `Rekening`, MAX(`BankTransacties_ID`) AS nieuwste " +
            $"            FROM `banktransacties` WHERE `Rekening` IN ({namen}) " +
            "            GROUP BY `Rekening`) n " +
            "       ON n.`Rekening` = t.`Rekening` AND n.nieuwste = t.`BankTransacties_ID`" +
            ") laatste", cn);

        for (var i = 0; i < rekeningen.Count; i++)
            cmd.Parameters.AddWithValue("@s" + i, rekeningen[i]);

        try
        {
            var res = await cmd.ExecuteScalarAsync();
            return res is null or DBNull ? null : Convert.ToDecimal(res);
        }
        catch { return null; }
    }

    public async Task<List<int>> GetPasnummersAsync(IEnumerable<string> rekeningen)
    {
        var lijst = new List<int>();
        var toegestaan = rekeningen.ToList();
        if (toegestaan.Count == 0) return lijst;

        var namen = string.Join(",", toegestaan.Select((_, i) => "@r" + i));
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            $"SELECT DISTINCT `Pasnummer` FROM `banktransacties` " +
            $" WHERE `Pasnummer` IS NOT NULL AND `Rekening` IN ({namen}) ORDER BY `Pasnummer`", cn);

        for (var i = 0; i < toegestaan.Count; i++)
            cmd.Parameters.AddWithValue("@r" + i, toegestaan[i]);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            if (!r.IsDBNull(0)) lijst.Add(Convert.ToInt32(r.GetValue(0)));

        return lijst;
    }

    // ============================================================
    //  Detail
    // ============================================================
    public async Task<List<GekoppeldeFactuur>> GekoppeldeFacturenAsync(int transactieId)
    {
        var lijst = new List<GekoppeldeFactuur>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT 0, f.`FacturenInkomend-ID`, COALESCE(f.`FactuurNummer`, ''), COALESCE(r.`name`, ''), f.`DatumFactuur`, " +
            "       COALESCE(f.`BedragExBTW`, 0) + COALESCE(f.`BTW`, 0), COALESCE(f.`Betaald`, 0) <> 0 " +
            "  FROM `banktransacties_facturen_crossref` x " +
            "  JOIN `FacturenInkomend` f ON f.`FacturenInkomend-ID` = x.`Factureninkomend-id` " +
            "  LEFT JOIN `Relations` r ON r.`id_supplier` = f.`Bedrijf` " +
            " WHERE x.`Banktransacties-id` = @id " +
            "UNION ALL " +
            "SELECT 1, i.`Invoice-id`, COALESCE(i.`Invoicenumber`, ''), COALESCE(k.`name`, ''), i.`Date invoice`, " +
            "       COALESCE(i.`Total incl`, 0), COALESCE(i.`Betaald`, 0) <> 0 " +
            "  FROM `banktransacties_facturen_crossref` x " +
            "  JOIN `Invoices` i ON i.`Invoice-id` = x.`Facturenuitgaand-id` " +
            "  LEFT JOIN `Relations` k ON k.`id_supplier` = i.`Customer-id` " +
            " WHERE x.`Banktransacties-id` = @id " +
            "ORDER BY 5, 3", cn);
        cmd.Parameters.AddWithValue("@id", transactieId);
        await using var r2 = await cmd.ExecuteReaderAsync();
        while (await r2.ReadAsync())
            lijst.Add(new GekoppeldeFactuur(Convert.ToInt32(r2.GetValue(0)) == 1, r2.GetInt32(1), r2.GetString(2), r2.GetString(3),
                r2.IsDBNull(4) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r2.GetValue(4))),
                Convert.ToDecimal(r2.GetValue(5)), Convert.ToInt64(r2.GetValue(6)) != 0));
        return lijst;
    }

    // ---- handmatig koppelen ----

    /// <summary>
    /// De kolommen van een factuurkant: inkomend (FacturenInkomend) of uitgaand (Invoices). Bv = de BV van de factuur
    /// (Admin / Werkmaatschappij; leeg = MDE Automation, 5254, zoals bij projecten): factuurnummers zijn per BV, dus
    /// 2026011 bestaat bij meerdere BV's.
    /// </summary>
    private static (string From, string Id, string Nr, string Datum, string Bedrag, string Betaald, string Oms, string Kruis, string Bv) Kant(bool verkoop)
        => verkoop
            ? ("`Invoices` f LEFT JOIN `Relations` r ON r.`id_supplier` = f.`Customer-id`", "f.`Invoice-id`", "COALESCE(f.`Invoicenumber`, '')",
               "f.`Date invoice`", "COALESCE(f.`Total incl`, 0)", "COALESCE(f.`Betaald`, 0)",
               "CONCAT_WS(' ', f.`Description`, f.`PO_Klant`, f.`Referentie`)", "Facturenuitgaand-id",
               "COALESCE(NULLIF(f.`Werkmaatschappij`, 0), 5254)")
            : ("`FacturenInkomend` f LEFT JOIN `Relations` r ON r.`id_supplier` = f.`Bedrijf`", "f.`FacturenInkomend-ID`", "COALESCE(f.`FactuurNummer`, '')",
               "f.`DatumFactuur`", "(COALESCE(f.`BedragExBTW`, 0) + COALESCE(f.`BTW`, 0))", "COALESCE(f.`Betaald`, 0)",
               "CONCAT_WS(' ', f.`Omschrijving`, f.`Referentie_MDE`)", "Factureninkomend-id",
               "COALESCE(NULLIF(f.`Admin`, 0), 5254)");

    /// <summary>Mogelijke factuurnummers in een tekst: woorden van minstens 4 tekens met een cijfer, en losse cijferreeksen.</summary>
    public static List<string> NummersIn(string tekst)
    {
        var uit = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(tekst ?? "", @"[A-Za-z0-9][A-Za-z0-9\-/.]{2,}[A-Za-z0-9]"))
            if (m.Value.Any(char.IsDigit)) uit.Add(m.Value);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(tekst ?? "", @"\d{4,}"))
            uit.Add(m.Value);
        return uit.Distinct(StringComparer.OrdinalIgnoreCase).Take(20).ToList();
    }

    /// <summary>Een woord als bedrag: 1.234,56 / 1234,56 / 1234.56 / € 1234.</summary>
    public static decimal? AlsBedrag(string woord)
    {
        var s = woord.Replace("€", "").Trim();
        if (s.Length == 0 || !s.Any(char.IsDigit)) return null;
        if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^-?\d{1,3}(\.\d{3})+(,\d{1,2})?$|^-?\d+,\d{1,2}$"))
            s = s.Replace(".", "").Replace(",", ".");
        return decimal.TryParse(s, System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint,
                                System.Globalization.CultureInfo.InvariantCulture, out var d) ? Math.Abs(d) : null;
    }

    public async Task<List<FactuurKandidaat>> FactuurKandidatenAsync(int transactieId, bool verkoop, string? zoek, int max)
    {
        await using var cn = await OpenAsync();
        decimal bedrag = 0; DateTime? datum = null; var tekst = ""; int? bv = null; var iban = "";
        await using (var cmd = new MySqlCommand(
            "SELECT t.`Bedrag`, t.`Datum`, CONCAT_WS(' ', t.`Omschrijving`, t.`Betalingskenmerk`), " +
            "       (SELECT b.`BVid` FROM `Bankrekeningen` b WHERE REPLACE(b.`Rekeningnummer`, ' ', '') = REPLACE(t.`Rekening`, ' ', '') LIMIT 1), " +
            "       REPLACE(COALESCE(t.`Tegenrekening`, ''), ' ', '') " +
            "  FROM `banktransacties` t WHERE t.`BankTransacties_ID` = @t", cn))
        {
            cmd.Parameters.AddWithValue("@t", transactieId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return new();
            bedrag = r.IsDBNull(0) ? 0 : Math.Abs(Convert.ToDecimal(r.GetValue(0)));
            datum = r.IsDBNull(1) ? null : Convert.ToDateTime(r.GetValue(1));
            tekst = r.IsDBNull(2) ? "" : r.GetString(2);
            bv = r.IsDBNull(3) || Convert.ToInt64(r.GetValue(3)) == 0 ? null : Convert.ToInt32(r.GetValue(3));
            iban = r.IsDBNull(4) ? "" : r.GetString(4);
        }
        var nummers = NummersIn(tekst);
        var k = Kant(verkoop);

        var ibanTabel = await RelatieIbans.TabelAsync(cn);
        await using var q = new MySqlCommand("", cn);
        q.Parameters.AddWithValue("@t", transactieId);
        q.Parameters.AddWithValue("@iban", RelatieIbans.Schoon(iban));
        var waar = new List<string>
        {
            $"NOT EXISTS (SELECT 1 FROM `banktransacties_facturen_crossref` x WHERE x.`Banktransacties-id` = @t AND x.`{k.Kruis}` = {k.Id})",
        };
        // alleen facturen van de BV van deze rekening
        if (bv is int bvId) { waar.Add($"{k.Bv} = @bv"); q.Parameters.AddWithValue("@bv", bvId); }
        var woorden = (zoek ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (woorden.Length == 0)
        {
            // voorstellen: een nummer uit de omschrijving, of precies het bedrag
            var of = new List<string>();
            if (bedrag > 0) { of.Add($"ABS(ABS({k.Bedrag}) - @abs) < 0.005"); q.Parameters.AddWithValue("@abs", bedrag); }
            if (nummers.Count > 0)
            {
                of.Add($"{k.Nr} IN ({string.Join(",", nummers.Select((_, i) => "@n" + i))})");
                for (var i = 0; i < nummers.Count; i++) q.Parameters.AddWithValue("@n" + i, nummers[i]);
            }
            if (of.Count == 0) return new();
            waar.Add("(" + string.Join(" OR ", of) + ")");
        }
        else
        {
            for (var i = 0; i < woorden.Length && i < 6; i++)
            {
                var deel = $"({k.Nr} LIKE @w{i} OR r.`name` LIKE @w{i} OR {k.Oms} LIKE @w{i}";
                q.Parameters.AddWithValue("@w" + i, "%" + woorden[i] + "%");
                if (AlsBedrag(woorden[i]) is decimal b) { deel += $" OR ABS(ABS({k.Bedrag}) - @b{i}) < 0.005"; q.Parameters.AddWithValue("@b" + i, b); }
                waar.Add(deel + ")");
            }
        }
        q.CommandText =
            $"SELECT {k.Id}, {k.Nr}, COALESCE(r.`name`, ''), {k.Datum}, {k.Bedrag}, {k.Betaald}, COALESCE({k.Oms}, ''), " +
            $"       (SELECT COUNT(*) FROM `banktransacties_facturen_crossref` x WHERE x.`{k.Kruis}` = {k.Id} AND x.`Banktransacties-id` <> @t), " +
            $"       (@iban <> '' AND (UPPER(REPLACE(COALESCE(r.`IBAN`, ''), ' ', '')) = @iban{RelatieIbans.KentRekening("r.`id_supplier`", ibanTabel)})) " +
            $"  FROM {k.From} WHERE {string.Join(" AND ", waar)} ORDER BY {k.Datum} DESC LIMIT 200";

        var lijst = new List<FactuurKandidaat>();
        await using (var r = await q.ExecuteReaderAsync())
            while (await r.ReadAsync())
            {
                var nr = r.GetString(1);
                var b = Convert.ToDecimal(r.GetValue(4));
                lijst.Add(new FactuurKandidaat(verkoop, r.GetInt32(0), nr, r.GetString(2),
                    r.IsDBNull(3) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(3))), b,
                    Convert.ToInt64(r.GetValue(5)) != 0, r.GetString(6), Convert.ToInt32(r.GetValue(7)),
                    nr.Length > 0 && nummers.Contains(nr, StringComparer.OrdinalIgnoreCase),
                    bedrag > 0 && Math.Abs(Math.Abs(b) - bedrag) < 0.005m,
                    !r.IsDBNull(8) && Convert.ToInt64(r.GetValue(8)) != 0));
            }
        // beste eerst: nummer in de omschrijving, dan de tegenrekening van de relatie, dan zelfde bedrag, dan nog niet
        // elders gekoppeld, dan dichtst bij de datum
        var dag = datum is DateTime d0 ? DateOnly.FromDateTime(d0) : DateOnly.FromDateTime(DateTime.Today);
        lijst = lijst.Select(x => x with { Dagen = x.Datum is DateOnly fd ? dag.DayNumber - fd.DayNumber : null }).ToList();
        // voorstellen (geen zoektekst): alleen het bedrag is te weinig voor een oude of al gekoppelde factuur (wens gebruiker
        // 11-11-2026: een TME-factuur van 820 dagen oud, al elders gekoppeld). Zelf zoeken toont alles.
        if (woorden.Length == 0)
            lijst = lijst.Where(x => x.NummerInTekst || (x.IbanGelijk && x.BedragGelijk) || (x.BedragGelijk && x.DatumPast && x.Elders == 0)).ToList();
        // nummer > rekening > bedrag > datum past > nog nergens gekoppeld; dan de dichtstbijzijnde factuur vóór de betaling
        return lijst.OrderByDescending(x => (x.NummerInTekst ? 16 : 0) + (x.IbanGelijk ? 8 : 0) + (x.BedragGelijk ? 4 : 0)
                                            + (x.DatumPast ? 2 : 0) + (x.Elders == 0 ? 1 : 0))
                    .ThenBy(x => x.Dagen is int d ? (d >= -FactuurKandidaat.DagenVoor ? d : 100_000 - d) : int.MaxValue)
                    .Take(max).ToList();
    }

    public async Task KoppelFactuurAsync(int transactieId, bool verkoop, int factuurId, int? door = null)
    {
        var kolom = verkoop ? "Facturenuitgaand-id" : "Factureninkomend-id";
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            $"INSERT INTO `banktransacties_facturen_crossref` (`Banktransacties-id`, `{kolom}`, `Datum`) " +
            $"SELECT @t, @f, NOW() FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `banktransacties_facturen_crossref` " +
            $"  WHERE `Banktransacties-id` = @t AND `{kolom}` = @f)", cn);
        cmd.Parameters.AddWithValue("@t", transactieId);
        cmd.Parameters.AddWithValue("@f", factuurId);
        await cmd.ExecuteNonQueryAsync();
        try { await RelatieIbans.LeerAsync(cn, transactieId, verkoop, factuurId, door, "handmatig koppelen"); }
        catch { /* de koppeling staat er; de rekening leren is extra */ }
    }

    public async Task NeemRelatieRekeningOverAsync(int relatieId, int? door)
    {
        await using var cn = await OpenAsync();
        await RelatieIbans.SyncVanRelatieAsync(cn, relatieId, "relatie", door);
    }

    public async Task<bool> RekeningLijstAsync()
    {
        await using var cn = await OpenAsync();
        return await RelatieIbans.TabelAsync(cn) && await RelatieIbans.LijstAsync(cn);
    }

    public async Task<List<RelatieIban>> RelatieIbansAsync(int relatieId)
    {
        var lijst = new List<RelatieIban>();
        await using var cn = await OpenAsync();
        if (!await RelatieIbans.TabelAsync(cn)) return lijst;
        var uitgebreid = await RelatieIbans.LijstAsync(cn);
        await using var cmd = new MySqlCommand(
            "SELECT ri.`RelatieIbanID`, ri.`IBAN`, ri.`Bron`, ri.`AangemaaktOp`, COALESCE(w.`NaamVoluit`, '') " +
            (uitgebreid ? ", COALESCE(ri.`BIC`, ''), COALESCE(ri.`Omschrijving`, ''), ri.`Standaard` " : "") +
            "  FROM `RelatieIbans` ri LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = ri.`AangemaaktDoor` " +
            " WHERE ri.`RelatieID` = @r ORDER BY " + (uitgebreid ? "ri.`Standaard` DESC, " : "") + "ri.`AangemaaktOp`", cn);
        cmd.Parameters.AddWithValue("@r", relatieId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new RelatieIban(r.GetInt32(0), r.GetString(1), r.GetString(2),
                r.IsDBNull(3) ? null : Convert.ToDateTime(r.GetValue(3)), r.GetString(4),
                uitgebreid ? r.GetString(5) : "", uitgebreid ? r.GetString(6) : "",
                uitgebreid && Convert.ToInt64(r.GetValue(7)) != 0));
        return lijst;
    }

    /// <summary>
    /// De standaardrekening van de relatie in Relations.IBAN/BIC zetten. Zonder standaard blijft Relations ongemoeid (een
    /// IBAN die buiten de lijst om is ingevuld, bijvoorbeeld in Access, gaat zo niet verloren); <paramref name="leeg"/> maakt
    /// ze leeg (de enige rekening is weggehaald).
    /// </summary>
    private static async Task ZetRelatieRekeningAsync(MySqlConnection cn, MySqlTransaction tx, int relatieId, bool leeg = false)
    {
        await using var cmd = new MySqlCommand(leeg
            ? "UPDATE `Relations` SET `IBAN` = NULL, `BIC` = NULL WHERE `id_supplier` = @r"
            : "UPDATE `Relations` r JOIN `RelatieIbans` ri ON ri.`RelatieID` = r.`id_supplier` AND ri.`Standaard` = 1 " +
              "   SET r.`IBAN` = ri.`IBAN`, r.`BIC` = ri.`BIC` WHERE r.`id_supplier` = @r", cn, tx);
        cmd.Parameters.AddWithValue("@r", relatieId);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string?> BewaarRelatieRekeningAsync(int relatieId, int id, string iban, string bic, string omschrijving, int? door)
    {
        var schoon = Bankgegevens.Schoon(iban);
        var b = Bankgegevens.BicUit(bic);
        if (b.Length > 0 && !Bankgegevens.BicGeldig(b)) return $"{b} is geen geldige BIC (8 of 11 tekens, bijvoorbeeld RABONL2U).";
        // Buiten de IBAN-landen (Hong Kong, China, VS…) mag het gewone rekeningnummer, met de BIC erbij (melding Michiel 9-12-2026)
        if (!Bankgegevens.IbanGeldig(schoon) && !Bankgegevens.BuitenlandsRekeningnummer(schoon, b))
            return System.Text.RegularExpressions.Regex.IsMatch(schoon, "^[A-Z]{2}[0-9]{2}")
                ? $"{schoon} is geen geldige IBAN (het controlegetal klopt niet)."
                : $"{schoon} is geen IBAN. Een rekening in een land zonder IBAN (bv. Hong Kong) kan wel: vul dan ook de BIC van de bank in.";
        if (b.Length == 0) b = Bankgegevens.BicUitIban(schoon) ?? "";
        omschrijving = omschrijving.Trim();
        if (omschrijving.Length > 100) omschrijving = omschrijving[..100];

        await using var cn = await OpenAsync();
        if (!await RelatieIbans.TabelAsync(cn) || !await RelatieIbans.LijstAsync(cn))
            return "Eerst moet RelatieRekeningen_MariaDB.sql op de database gedraaid worden.";
        await using var tx = await cn.BeginTransactionAsync();
        await using (var dub = new MySqlCommand(
            "SELECT COUNT(*) FROM `RelatieIbans` WHERE `RelatieID` = @r AND `IBAN` = @iban AND `RelatieIbanID` <> @id", cn, tx))
        {
            dub.Parameters.AddWithValue("@r", relatieId);
            dub.Parameters.AddWithValue("@iban", schoon);
            dub.Parameters.AddWithValue("@id", id);
            if (Convert.ToInt64(await dub.ExecuteScalarAsync()) > 0) return $"{schoon} staat al in de lijst van deze relatie.";
        }
        if (id == 0)
        {
            // de eerste rekening (of de eerste na het leegmaken) wordt de standaard
            await using var cmd = new MySqlCommand(
                "INSERT INTO `RelatieIbans` (`RelatieID`, `IBAN`, `BIC`, `Omschrijving`, `Standaard`, `Bron`, `AangemaaktOp`, `AangemaaktDoor`) " +
                "SELECT @r, @iban, NULLIF(@bic, ''), NULLIF(@oms, ''), " +
                "       NOT EXISTS (SELECT 1 FROM `RelatieIbans` x WHERE x.`RelatieID` = @r AND x.`Standaard` = 1), " +
                "       'handmatig', NOW(), @door", cn, tx);
            cmd.Parameters.AddWithValue("@r", relatieId);
            cmd.Parameters.AddWithValue("@iban", schoon);
            cmd.Parameters.AddWithValue("@bic", b);
            cmd.Parameters.AddWithValue("@oms", omschrijving);
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        else
        {
            await using var cmd = new MySqlCommand(
                "UPDATE `RelatieIbans` SET `IBAN` = @iban, `BIC` = NULLIF(@bic, ''), `Omschrijving` = NULLIF(@oms, ''), " +
                "       `GewijzigdOp` = NOW(), `GewijzigdDoor` = @door WHERE `RelatieIbanID` = @id AND `RelatieID` = @r", cn, tx);
            cmd.Parameters.AddWithValue("@r", relatieId);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@iban", schoon);
            cmd.Parameters.AddWithValue("@bic", b);
            cmd.Parameters.AddWithValue("@oms", omschrijving);
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            if (await cmd.ExecuteNonQueryAsync() == 0) return "Deze rekening bestaat niet meer; vernieuw de lijst.";
        }
        await ZetRelatieRekeningAsync(cn, tx, relatieId);
        await tx.CommitAsync();
        return null;
    }

    public async Task<string?> MaakStandaardRekeningAsync(int relatieId, int id, int? door)
    {
        await using var cn = await OpenAsync();
        if (!await RelatieIbans.TabelAsync(cn) || !await RelatieIbans.LijstAsync(cn))
            return "Eerst moet RelatieRekeningen_MariaDB.sql op de database gedraaid worden.";
        await using var tx = await cn.BeginTransactionAsync();
        await using (var cmd = new MySqlCommand(
            "UPDATE `RelatieIbans` SET `Standaard` = (`RelatieIbanID` = @id), " +
            "       `GewijzigdOp` = IF(`RelatieIbanID` = @id, NOW(), `GewijzigdOp`), " +
            "       `GewijzigdDoor` = IF(`RelatieIbanID` = @id, @door, `GewijzigdDoor`) WHERE `RelatieID` = @r", cn, tx))
        {
            cmd.Parameters.AddWithValue("@r", relatieId);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@door", (object?)door ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }
        await ZetRelatieRekeningAsync(cn, tx, relatieId);
        await tx.CommitAsync();
        return null;
    }

    public async Task<string?> VerwijderRelatieIbanAsync(int id)
    {
        await using var cn = await OpenAsync();
        if (!await RelatieIbans.TabelAsync(cn)) return "De tabel RelatieIbans bestaat niet.";
        var lijst = await RelatieIbans.LijstAsync(cn);
        await using var tx = await cn.BeginTransactionAsync();
        int relatie = 0; var standaard = false; long anderen = 0;
        await using (var cmd = new MySqlCommand(
            "SELECT `RelatieID`, " + (lijst ? "`Standaard`" : "0") + ", " +
            "       (SELECT COUNT(*) FROM `RelatieIbans` x WHERE x.`RelatieID` = ri.`RelatieID` AND x.`RelatieIbanID` <> ri.`RelatieIbanID`) " +
            "  FROM `RelatieIbans` ri WHERE `RelatieIbanID` = @id", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;   // al weg
            relatie = r.GetInt32(0); standaard = Convert.ToInt64(r.GetValue(1)) != 0; anderen = Convert.ToInt64(r.GetValue(2));
        }
        if (standaard && anderen > 0) return "Dit is de standaardrekening. Maak eerst een andere rekening de standaard.";
        await using (var cmd = new MySqlCommand("DELETE FROM `RelatieIbans` WHERE `RelatieIbanID` = @id", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
        if (standaard) await ZetRelatieRekeningAsync(cn, tx, relatie, leeg: true);   // de enige: IBAN/BIC van de relatie leeg
        await tx.CommitAsync();
        return null;
    }

    public async Task<string?> OntkoppelFactuurAsync(int transactieId, bool verkoop, int factuurId)
    {
        await using var cn = await OpenAsync();
        if (verkoop)
        {
            // een koppeling die bij een geregistreerde (deel)betaling hoort, gaat via de betalingen van de factuur
            await using var t = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'FactuurBetalingen'", cn);
            if (Convert.ToInt64(await t.ExecuteScalarAsync()) > 0)
            {
                await using var b = new MySqlCommand(
                    "SELECT COUNT(*) FROM `FactuurBetalingen` WHERE `BanktransactieID` = @t AND `FactuurID` = @f", cn);
                b.Parameters.AddWithValue("@t", transactieId);
                b.Parameters.AddWithValue("@f", factuurId);
                if (Convert.ToInt64(await b.ExecuteScalarAsync()) > 0)
                    return "Deze koppeling hoort bij een geregistreerde betaling; haal die betaling weg bij de factuur (Betalingen).";
            }
        }
        var kolom = verkoop ? "Facturenuitgaand-id" : "Factureninkomend-id";
        await using var cmd = new MySqlCommand(
            $"DELETE FROM `banktransacties_facturen_crossref` WHERE `Banktransacties-id` = @t AND `{kolom}` = @f", cn);
        cmd.Parameters.AddWithValue("@t", transactieId);
        cmd.Parameters.AddWithValue("@f", factuurId);
        await cmd.ExecuteNonQueryAsync();
        return null;
    }

    public async Task<BanktransactieDetail?> GetDetailAsync(int id)
    {
        await using var cn = await OpenAsync();
        var bekend = await RelatieIbans.TabelAsync(cn)
            ? " OR EXISTS (SELECT 1 FROM `RelatieIbans` ri WHERE ri.`RelatieID` = rel.`id_supplier` " +
              "             AND ri.`IBAN` = UPPER(REPLACE(t.`Tegenrekening`, ' ', '')))"
            : "";
        await using var cmd = new MySqlCommand(
            "SELECT t.*, COALESCE(w.`NaamVoluit`, '') AS ImportDoor, " +
            // de relatie(s) met de tegenrekening als IBAN, en de BV van de eigen rekening (wens gebruiker 11-11-2026)
            "       (SELECT GROUP_CONCAT(DISTINCT rel.`name` ORDER BY rel.`name` SEPARATOR ' / ') FROM `Relations` rel " +
            "         WHERE COALESCE(t.`Tegenrekening`, '') <> '' " +
            "           AND (UPPER(REPLACE(rel.`IBAN`, ' ', '')) = UPPER(REPLACE(t.`Tegenrekening`, ' ', ''))" + bekend + ")) AS TegenRelatie, " +
            "       (SELECT COALESCE(NULLIF(bv.`Afkorting`, ''), bv.`name`) FROM `Bankrekeningen` b " +
            "          JOIN `Relations` bv ON bv.`id_supplier` = b.`BVid` " +
            "         WHERE REPLACE(b.`Rekeningnummer`, ' ', '') = REPLACE(t.`Rekening`, ' ', '') LIMIT 1) AS RekeningBv " +
            "  FROM `banktransacties` t " +
            "  LEFT JOIN `Werknemers` w ON w.`Werknemer-id` = t.`GeimporteerdDoor` " +
            " WHERE t.`BankTransacties_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", id);

        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;

        // Op naam lezen: zo maakt de volgorde van de kolommen niet uit.
        string S(string kolom)
        {
            try { var v = r[kolom]; return v is DBNull ? "" : v.ToString() ?? ""; }
            catch { return ""; }
        }
        decimal? M(string kolom)
        {
            try { var v = r[kolom]; return v is DBNull ? null : Convert.ToDecimal(v); }
            catch { return null; }
        }
        DateTime? D(string kolom)
        {
            try { var v = r[kolom]; return v is DBNull ? null : Convert.ToDateTime(v); }
            catch { return null; }
        }
        int? I(string kolom)
        {
            try { var v = r[kolom]; return v is DBNull ? null : Convert.ToInt32(v); }
            catch { return null; }
        }

        return new BanktransactieDetail
        {
            Id = id,
            Rekening = S("Rekening"),
            Bic = S("BIC"),
            Munt = S("Munt"),
            Volgnummer = I("VolgNr"),

            Datum = D("Datum"),
            Rentedatum = D("RenteDatum"),
            Verwerkingsdatum = D("Verwerkingsdatum"),
            Importdatum = D("Importdatum"),
            GeimporteerdDoor = S("ImportDoor"),

            Bedrag = M("Bedrag") ?? 0,
            SaldoNa = M("Saldo na trn"),
            Sombedrag = M("SomBedrag"),
            OorspronkelijkBedrag = M("OorspronkelijkeBedrag"),
            OorspronkelijkeMunt = S("OorspronkelijkeMunt"),

            Omschrijving = S("Omschrijving"),
            Tegenrekening = S("Tegenrekening"),
            TegenrekeningRelatie = S("TegenRelatie"),
            RekeningBv = S("RekeningBv"),
            GrootboekId = I("GrootboekID"),
            NaamTegenpartij = S("NaamTegenpartij"),
            NaamUiteindelijkePartij = S("NaamUiteindelijkePartij"),
            NaamInitierendePartij = S("NaamInitierendePartij"),
            BicTegenpartij = S("BICtegenpartij"),

            Code = S("Code"),
            BatchId = S("BatchID"),
            Transactiereferentie = S("Transactiereferentie"),
            MachtigingsKenmerk = S("MachtigingsKenmerk"),
            IncassantId = S("IncassantID"),
            Betalingskenmerk = S("Betalingskenmerk"),
            RedenRetour = S("RedenRetour"),

            Opmerking = S("Opmerking"),
            Pasnummer = I("Pasnummer"),
        };
    }

    public async Task ZetOpmerkingAsync(int id, string? opmerking)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "UPDATE `banktransacties` SET `Opmerking` = @o WHERE `BankTransacties_ID` = @id", cn);
        cmd.Parameters.AddWithValue("@o", (opmerking ?? "").Length > 50
            ? opmerking![..50] : (object?)opmerking ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ============================================================
    //  Importeren van een Rabobank-CSV
    //
    //  Eén op één overgenomen uit het Access-formulier @ImportBank:
    //  dezelfde kolomvolgorde, dezelfde ontdubbeling (volgnummer per rekening;
    //  de spaarrekening heeft geen volgnummer en gaat op saldo + bedrag +
    //  datum), dezelfde inkortingen per veld en hetzelfde uitlezen van het
    //  pasnummer uit de omschrijving.
    // ============================================================

    // Wat er in de CSV van de bank staat, op volgorde (kolom 0 t/m 24).
    private const int KolIban = 0, KolMunt = 1, KolBic = 2, KolVolgnr = 3, KolDatum = 4,
                      KolRentedatum = 5, KolBedrag = 6, KolSaldoNa = 7, KolTegenrekening = 8,
                      KolNaamTegenpartij = 9, KolNaamUiteindelijk = 10, KolNaamInitierend = 11,
                      KolBicTegenpartij = 12, KolCode = 13, KolBatchId = 14, KolReferentie = 15,
                      KolMachtiging = 16, KolIncassant = 17, KolBetalingskenmerk = 18,
                      KolOmschrijving1 = 19, KolOmschrijving2 = 20, KolOmschrijving3 = 21,
                      KolRedenRetour = 22, KolOorspronkelijkBedrag = 23, KolOorspronkelijkeMunt = 24;

    public async Task<BankImportResultaat> ImporteerAsync(string csv, int? doorWerknemerId, Action<int, int>? voortgang = null)
    {
        var fouten = new List<string>();
        var rijen = LeesCsv(csv, Scheidingsteken(csv));

        if (rijen.Count == 0)
            return new(0, 0, 0, new List<string> { "Het bestand is leeg." });

        // iBanFirst ("enhanced-….csv", puntkomma's): eigen kolommen (wens gebruiker 11-11-2026)
        if (rijen[0].Any(k => k.Trim().Equals("AccountIdentification", StringComparison.OrdinalIgnoreCase))
            && rijen[0].Any(k => k.Trim().Equals("Identificatie", StringComparison.OrdinalIgnoreCase)))
            return await ImporteerIbanFirstAsync(rijen, doorWerknemerId, voortgang);

        // Creditcard-export (RA_CC_…csv, "Rabo BusinessCard"): eigen kolommen. Moet vóór de IBAN-controle hieronder, want
        // die kopregel noemt ook "Tegenrekening IBAN" en dan zouden de kaartregels op de betaalrekening belanden.
        if (rijen[0].Any(k => k.Trim().Equals("Creditcard Nummer", StringComparison.OrdinalIgnoreCase)))
            return await ImporteerCreditcardAsync(rijen, doorWerknemerId, voortgang);

        // Een snelle zekerheid dat dit echt een bankbestand is: de kopregel van de
        // Rabobank begint met IBAN/BBAN. Zo voorkomen we dat een willekeurige CSV
        // als transacties in de boeken belandt.
        if (!string.Join(",", rijen[0]).Contains("IBAN", StringComparison.OrdinalIgnoreCase))
            return new(0, 0, 0, new List<string>
            {
                "De kopregel bevat geen 'IBAN' — dit lijkt geen transactiebestand van de bank. " +
                "Download de transacties op rabobank.nl als CSV en probeer het opnieuw."
            });

        int verwerkt = 0, toegevoegd = 0, alAanwezig = 0;

        await using var cn = await OpenAsync();

        foreach (var rij in rijen.Skip(1))
        {
            verwerkt++;
            voortgang?.Invoke(verwerkt, rijen.Count - 1);
            var regelnummer = verwerkt + 1;   // +1 voor de kopregel, zoals je in Excel telt

            // Access verving de backslash door een liggend streepje; dat houden we
            // aan zodat nieuwe regels niet afwijken van tien jaar bestaande data.
            string V(int i) => i < rij.Length ? rij[i].Replace('\\', '_').Trim() : "";

            // Voor de omschrijving juist NIET per stuk trimmen: de bank knipt de
            // tekst in stukken van 35 tekens, en valt die knip op een spatie, dan
            // zouden twee woorden aan elkaar plakken.
            string Ruw(int i) => i < rij.Length ? rij[i].Replace('\\', '_') : "";

            // Genormaliseerd opslaan (hoofdletters, zonder spaties): zo matcht de
            // rekening altijd met het overzichtsfilter.
            var iban = V(KolIban).Replace(" ", "").ToUpperInvariant();
            if (!IbanKlopt(iban))
            {
                // Net als in Access stopt de import hier helemaal: een fout IBAN
                // betekent vrijwel zeker een verkeerd of beschadigd bestand.
                fouten.Add($"Regel {regelnummer}: '{iban}' is geen geldig IBAN. De import is gestopt; " +
                           "er is verder niets meer ingelezen.");
                break;
            }

            var datum = DatumUit(V(KolDatum));
            if (datum is null)
            {
                fouten.Add($"Regel {regelnummer}: '{V(KolDatum)}' is geen datum (verwacht: jjjj-mm-dd). " +
                           "Regel overgeslagen.");
                continue;
            }

            var volgnr = long.TryParse(V(KolVolgnr), out var vn) ? vn : 0;

            // Bedragen streng lezen. Zou een onleesbaar bedrag stil nul worden, dan
            // zou de ontdubbeling van de spaarrekening (saldo + bedrag + datum)
            // regels als 'al aanwezig' aanzien en stilletjes laten vallen.
            if (!ProbeerGeld(V(KolBedrag), out var bedrag))
            {
                fouten.Add($"Regel {regelnummer}: '{V(KolBedrag)}' is geen bedrag. Regel overgeslagen.");
                continue;
            }
            if (!ProbeerGeld(V(KolSaldoNa), out var saldoNa))
            {
                fouten.Add($"Regel {regelnummer}: '{V(KolSaldoNa)}' is geen saldo. Regel overgeslagen.");
                continue;
            }

            // ---- staat hij er al? ----
            bool bestaat;
            if (volgnr != 0)
            {
                await using var kijk = new MySqlCommand(
                    "SELECT COUNT(*) FROM `banktransacties` " +
                    " WHERE `VolgNr` = @v AND `Rekening` = @r", cn);
                kijk.Parameters.AddWithValue("@v", volgnr);
                kijk.Parameters.AddWithValue("@r", iban);
                bestaat = Convert.ToInt64(await kijk.ExecuteScalarAsync()) > 0;
            }
            else
            {
                // Spaarrekening: geen volgnummer, dus herkennen op de combinatie.
                // De CAST is er voor het geval de kolommen als DOUBLE zijn omgezet
                // uit Access: dan zou een rechtstreekse vergelijking op een enkel
                // bitje kunnen missen.
                await using var kijk = new MySqlCommand(
                    "SELECT COUNT(*) FROM `banktransacties` " +
                    " WHERE CAST(`Saldo na trn` AS DECIMAL(15,2)) = @s " +
                    "   AND CAST(`Bedrag` AS DECIMAL(15,2)) = @b " +
                    "   AND DATE(`Datum`) = @d", cn);
                kijk.Parameters.AddWithValue("@s", saldoNa);
                kijk.Parameters.AddWithValue("@b", bedrag);
                kijk.Parameters.AddWithValue("@d", datum.Value);
                bestaat = Convert.ToInt64(await kijk.ExecuteScalarAsync()) > 0;
            }

            if (bestaat) { alAanwezig++; continue; }

            // ---- toevoegen ----
            var omschrijving = ZonderDubbeleSpaties(
                (Ruw(KolOmschrijving1) + Ruw(KolOmschrijving2) + Ruw(KolOmschrijving3))
                .Replace('\'', '_')).Trim();

            await using var voeg = new MySqlCommand(
                "INSERT INTO `banktransacties` " +
                "(`Rekening`, `Munt`, `BIC`, `VolgNr`, `Datum`, `RenteDatum`, " +
                " `Bedrag`, `SomBedrag`, `Saldo na trn`, " +
                " `Tegenrekening`, `NaamTegenpartij`, `NaamUiteindelijkePartij`, `NaamInitierendePartij`, " +
                " `BICtegenpartij`, `Code`, `BatchID`, `Transactiereferentie`, `MachtigingsKenmerk`, " +
                " `IncassantID`, `Betalingskenmerk`, `Omschrijving`, `Pasnummer`, `RedenRetour`, " +
                " `OorspronkelijkeBedrag`, `OorspronkelijkeMunt`, " +
                " `Importdatum`, `GeimporteerdDoor`, `Opmerking`) VALUES " +
                "(@rekening, @munt, @bic, @volgnr, @datum, @rente, " +
                " @bedrag, @bedrag, @saldo, " +
                " @tegen, @naamTegen, @naamUit, @naamInit, " +
                " @bicTegen, @code, @batch, @referentie, @machtiging, " +
                " @incassant, @kenmerk, @omschrijving, @pas, @retour, " +
                " @oorBedrag, @oorMunt, " +
                " @nu, @door, '')", cn);

            voeg.Parameters.AddWithValue("@rekening", iban);
            voeg.Parameters.AddWithValue("@munt", V(KolMunt));
            voeg.Parameters.AddWithValue("@bic", V(KolBic));
            voeg.Parameters.AddWithValue("@volgnr", volgnr);
            voeg.Parameters.AddWithValue("@datum", datum.Value);
            voeg.Parameters.AddWithValue("@rente", (object?)DatumUit(V(KolRentedatum)) ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@bedrag", bedrag);
            voeg.Parameters.AddWithValue("@saldo", saldoNa);

            voeg.Parameters.AddWithValue("@tegen", Kort(V(KolTegenrekening), 40));
            voeg.Parameters.AddWithValue("@naamTegen", Kort(V(KolNaamTegenpartij), 50));
            voeg.Parameters.AddWithValue("@naamUit", Kort(V(KolNaamUiteindelijk), 50));
            voeg.Parameters.AddWithValue("@naamInit", Kort(V(KolNaamInitierend), 50));
            voeg.Parameters.AddWithValue("@bicTegen", Kort(V(KolBicTegenpartij), 20));
            voeg.Parameters.AddWithValue("@code", Kort(V(KolCode), 5));
            voeg.Parameters.AddWithValue("@batch", Kort(V(KolBatchId), 30));
            voeg.Parameters.AddWithValue("@referentie", Kort(V(KolReferentie), 50));
            voeg.Parameters.AddWithValue("@machtiging", Kort(V(KolMachtiging), 50));
            voeg.Parameters.AddWithValue("@incassant", Kort(V(KolIncassant), 50));
            voeg.Parameters.AddWithValue("@kenmerk", Kort(V(KolBetalingskenmerk), 50));

            voeg.Parameters.AddWithValue("@omschrijving", omschrijving);
            voeg.Parameters.AddWithValue("@pas", (object?)PasnummerUit(omschrijving) ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@retour", V(KolRedenRetour));
            voeg.Parameters.AddWithValue("@oorBedrag", Geld(V(KolOorspronkelijkBedrag)));
            voeg.Parameters.AddWithValue("@oorMunt", V(KolOorspronkelijkeMunt));

            voeg.Parameters.AddWithValue("@nu", Importdatum());
            voeg.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);

            try
            {
                await voeg.ExecuteNonQueryAsync();
                toegevoegd++;
            }
            catch (Exception ex)
            {
                fouten.Add($"Regel {regelnummer}: opslaan mislukt — {ex.Message}. De import is gestopt.");
                break;
            }
        }

        // Bij een bestand in het verkeerde formaat zou elke regel een fout geven;
        // twintig is genoeg om te zien wat er aan de hand is.
        if (fouten.Count > 20)
        {
            var rest = fouten.Count - 20;
            fouten = fouten.Take(20).ToList();
            fouten.Add($"… en nog {rest} vergelijkbare regels.");
        }

        return new(verwerkt, toegevoegd, alAanwezig, fouten);
    }

    // ============================================================
    //  Creditcard-export van de Rabobank (wens gebruiker 11-11-2026)
    //
    //  Kolommen: Tegenrekening IBAN (de rekening waarvan de kaart wordt afgerekend), Munt, Creditcard Nummer (laatste 4),
    //  Productnaam, Creditcard Regel1 (kaarthouder), Regel2 (bedrijf), Transactiereferentie (uniek per kaart), Datum,
    //  Bedrag (+/-), Omschrijving (25 tekens winkel, 13 plaats, 3 land, soms "Token: …"), Oorspr bedrag/munt, Koers.
    //  De kaart is een rekening met Soort = creditcard en het kaartnummer als rekeningnummer; de regels komen met dat
    //  nummer in banktransacties.Rekening, zodat koppelen aan facturen, grootboek en rechten net zo werken.
    //  Geen saldo in de export: Saldo na trn blijft leeg (het saldo-overzicht slaat lege saldi over).
    // ============================================================
    private async Task<BankImportResultaat> ImporteerCreditcardAsync(List<string[]> rijen, int? doorWerknemerId, Action<int, int>? voortgang)
    {
        var kop = rijen[0].Select(k => k.Trim()).ToList();
        int Kol(string naam) => kop.FindIndex(k => k.Equals(naam, StringComparison.OrdinalIgnoreCase));
        int kIban = Kol("Tegenrekening IBAN"), kMunt = Kol("Munt"), kKaart = Kol("Creditcard Nummer"), kProduct = Kol("Productnaam"),
            kHouder = Kol("Creditcard Regel1"), kRef = Kol("Transactiereferentie"), kDatum = Kol("Datum"), kBedrag = Kol("Bedrag"),
            kOms = Kol("Omschrijving"), kOorBedrag = Kol("Oorspr bedrag"), kOorMunt = Kol("Oorspr munt");
        if (kKaart < 0 || kDatum < 0 || kBedrag < 0)
            return new(0, 0, 0, new List<string> { "Dit lijkt geen creditcard-export: de kolommen Creditcard Nummer, Datum of Bedrag ontbreken." });

        var fouten = new List<string>();
        int verwerkt = 0, toegevoegd = 0, alAanwezig = 0;

        await using var cn = await OpenAsync();
        var soort = await SoortKolomAsync(cn);

        // de kaarten zoals ze bij Bankrekeningen staan (rekeningnummer = kaartnummer)
        var kaarten = new Dictionary<string, (int Id, string Via)>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new MySqlCommand(
            "SELECT `Bankrekeningen_id`, REPLACE(COALESCE(`Rekeningnummer`, ''), ' ', ''), " +
            (soort ? "COALESCE(`AfgerekendVia`, '') " : "'' ") +
            "  FROM `Bankrekeningen`" + (soort ? " WHERE `Soort` = 1" : ""), cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                if (rd.GetString(1).Length > 0) kaarten[rd.GetString(1)] = (rd.GetInt32(0), rd.GetString(2));

        var onbekend = new Dictionary<string, (string Wat, int Aantal)>();
        var viaGezet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rij in rijen.Skip(1))
        {
            string V(int i) => i >= 0 && i < rij.Length ? rij[i].Replace('\\', '_').Trim() : "";
            if (rij.All(string.IsNullOrWhiteSpace)) continue;
            verwerkt++;
            voortgang?.Invoke(verwerkt, rijen.Count - 1);
            var regelnummer = verwerkt + 1;

            var kaart = V(kKaart).Replace(" ", "");
            if (!kaarten.TryGetValue(kaart, out var rekening))
            {
                var wat = string.Join(", ", new[] { V(kProduct), V(kHouder) }.Where(x => x.Length > 0));
                onbekend[kaart] = (wat, (onbekend.TryGetValue(kaart, out var o) ? o.Aantal : 0) + 1);
                continue;
            }

            // het IBAN waarvan de kaart wordt afgerekend: eenmalig invullen als het nog leeg is
            var via = V(kIban).Replace(" ", "").ToUpperInvariant();
            if (soort && rekening.Via.Length == 0 && IbanKlopt(via) && viaGezet.Add(kaart))
            {
                await using var zet = new MySqlCommand(
                    "UPDATE `Bankrekeningen` SET `AfgerekendVia` = @via WHERE `Bankrekeningen_id` = @id " +
                    "   AND COALESCE(`AfgerekendVia`, '') = ''", cn);
                zet.Parameters.AddWithValue("@via", via);
                zet.Parameters.AddWithValue("@id", rekening.Id);
                await zet.ExecuteNonQueryAsync();
            }

            var datum = DatumUit(V(kDatum));
            if (datum is null) { fouten.Add($"Regel {regelnummer}: '{V(kDatum)}' is geen datum (verwacht: jjjj-mm-dd). Regel overgeslagen."); continue; }
            if (!ProbeerGeld(V(kBedrag), out var bedrag)) { fouten.Add($"Regel {regelnummer}: '{V(kBedrag)}' is geen bedrag. Regel overgeslagen."); continue; }

            var referentie = Kort(V(kRef), 50);
            var ruw = V(kOms);
            var omschrijving = Kort(ZonderDubbeleSpaties(ruw.Replace('\'', '_')).Trim(), 200);
            // vaste breedte: de eerste 25 tekens zijn de winkel ("UBER   *TRIP", "TESLA MOTORS NETHERLANDS")
            var winkel = ZonderDubbeleSpaties((ruw.Length >= 38 ? ruw[..25] : ruw).Replace('\'', '_')).Trim();

            // ---- staat hij er al? (de referentie is uniek per kaart) ----
            await using (var kijk = new MySqlCommand(referentie.Length > 0
                ? "SELECT COUNT(*) FROM `banktransacties` WHERE `Rekening` = @r AND `Transactiereferentie` = @ref"
                : "SELECT COUNT(*) FROM `banktransacties` WHERE `Rekening` = @r AND DATE(`Datum`) = @d " +
                  "   AND CAST(`Bedrag` AS DECIMAL(15,2)) = @b AND `Omschrijving` = @o", cn))
            {
                kijk.Parameters.AddWithValue("@r", kaart);
                kijk.Parameters.AddWithValue("@ref", referentie);
                kijk.Parameters.AddWithValue("@d", datum.Value);
                kijk.Parameters.AddWithValue("@b", bedrag);
                kijk.Parameters.AddWithValue("@o", omschrijving);
                if (Convert.ToInt64(await kijk.ExecuteScalarAsync()) > 0) { alAanwezig++; continue; }
            }

            await using var voeg = new MySqlCommand(
                "INSERT INTO `banktransacties` " +
                "(`Rekening`, `Munt`, `BIC`, `VolgNr`, `Datum`, `Bedrag`, `SomBedrag`, `Saldo na trn`, " +
                " `Tegenrekening`, `NaamTegenpartij`, `NaamUiteindelijkePartij`, `NaamInitierendePartij`, `BICtegenpartij`, " +
                " `Code`, `BatchID`, `Transactiereferentie`, `MachtigingsKenmerk`, `IncassantID`, `Betalingskenmerk`, " +
                " `Omschrijving`, `Pasnummer`, `RedenRetour`, `OorspronkelijkeBedrag`, `OorspronkelijkeMunt`, " +
                " `Importdatum`, `GeimporteerdDoor`, `Opmerking`) VALUES " +
                "(@rekening, @munt, '', 0, @datum, @bedrag, @bedrag, NULL, " +
                " '', @winkel, '', @houder, '', " +
                " '', '', @referentie, '', '', '', " +
                " @omschrijving, NULL, '', @oorBedrag, @oorMunt, " +
                " @nu, @door, '')", cn);
            voeg.Parameters.AddWithValue("@rekening", kaart);
            voeg.Parameters.AddWithValue("@munt", Kort(V(kMunt), 5));
            voeg.Parameters.AddWithValue("@datum", datum.Value);
            voeg.Parameters.AddWithValue("@bedrag", bedrag);
            voeg.Parameters.AddWithValue("@winkel", Kort(winkel, 50));
            voeg.Parameters.AddWithValue("@houder", Kort(V(kHouder), 50));
            voeg.Parameters.AddWithValue("@referentie", referentie);
            voeg.Parameters.AddWithValue("@omschrijving", omschrijving);
            voeg.Parameters.AddWithValue("@oorBedrag", Geld(V(kOorBedrag)));
            voeg.Parameters.AddWithValue("@oorMunt", Kort(V(kOorMunt), 25));
            voeg.Parameters.AddWithValue("@nu", Importdatum());
            voeg.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
            try
            {
                await voeg.ExecuteNonQueryAsync();
                toegevoegd++;
            }
            catch (Exception ex)
            {
                fouten.Add($"Regel {regelnummer}: opslaan mislukt — {ex.Message}. De import is gestopt.");
                break;
            }
        }

        foreach (var (kaart, (wat, aantal)) in onbekend)
            fouten.Insert(0, $"Kaart {kaart}{(wat.Length > 0 ? $" ({wat})" : "")} staat niet bij Bankrekeningen: voeg hem daar toe als " +
                             $"creditcard met nummer {kaart} en importeer opnieuw. {aantal} regel(s) overgeslagen.");
        if (fouten.Count > 20)
        {
            var rest = fouten.Count - 20;
            fouten = fouten.Take(20).ToList();
            fouten.Add($"… en nog {rest} vergelijkbare regels.");
        }
        return new(verwerkt, toegevoegd, alAanwezig, fouten);
    }

    // ============================================================
    //  iBanFirst-export (wens gebruiker 11-11-2026)
    //
    //  "enhanced-<van>-<tot>.csv", puntkomma's, punt als decimaalteken. Kolommen: Identificatie (uniek), Boekingdatum,
    //  Valutadatum, Toestand (Afgerond), Type (Kosten / Uitgaande overschrijving / Binnenkomende overschrijving /
    //  buy & sell), Tegenpartij (alleen de naam, geen IBAN), Beschrijving, Communicatie (vaak het factuurnummer),
    //  Interne referentie (bundelt een betaling met zijn kosten), Gedebiteerd bedrag (negatief) of Gecrediteerd bedrag,
    //  Valuta, Note, Beginbedrag + Initial amount currency (bij omwisselen), AccountIdentification (het eigen IBAN; per
    //  munt een rekening). Geen saldo in de export: Saldo na trn blijft leeg, zoals bij de creditcards.
    //  Elke rekening moet bij Bankrekeningen staan; alleen Afgerond wordt ingelezen.
    // ============================================================
    private async Task<BankImportResultaat> ImporteerIbanFirstAsync(List<string[]> rijen, int? doorWerknemerId, Action<int, int>? voortgang)
    {
        var kop = rijen[0].Select(k => k.Trim()).ToList();
        int Kol(string naam) => kop.FindIndex(k => k.Equals(naam, StringComparison.OrdinalIgnoreCase));
        int kId = Kol("Identificatie"), kBoek = Kol("Boekingdatum"), kValuta = Kol("Valutadatum"), kToestand = Kol("Toestand"),
            kType = Kol("Type"), kTegen = Kol("Tegenpartij"), kBeschr = Kol("Beschrijving"), kComm = Kol("Communicatie"),
            kIntRef = Kol("Interne referentie"), kDebet = Kol("Gedebiteerd bedrag"), kCredit = Kol("Gecrediteerd bedrag"),
            kMunt = Kol("Valuta"), kNote = Kol("Note"), kBegin = Kol("Beginbedrag"), kBeginMunt = Kol("Initial amount currency"),
            kRek = Kol("AccountIdentification");
        if (kId < 0 || kBoek < 0 || kRek < 0 || (kDebet < 0 && kCredit < 0))
            return new(0, 0, 0, new List<string> { "Dit lijkt geen iBanFirst-export: de kolommen Identificatie, Boekingdatum, AccountIdentification of de bedragen ontbreken." });

        var fouten = new List<string>();
        int verwerkt = 0, toegevoegd = 0, alAanwezig = 0, nietAfgerond = 0;

        await using var cn = await OpenAsync();

        // de rekeningen zoals ze bij Bankrekeningen staan
        var bekend = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var cmd = new MySqlCommand("SELECT UPPER(REPLACE(COALESCE(`Rekeningnummer`, ''), ' ', '')) FROM `Bankrekeningen`", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                if (!rd.IsDBNull(0) && rd.GetString(0).Length > 0) bekend.Add(rd.GetString(0));
        var onbekend = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var rij in rijen.Skip(1))
        {
            string V(int i) => i >= 0 && i < rij.Length ? rij[i].Replace('\\', '_').Trim() : "";
            if (rij.All(string.IsNullOrWhiteSpace)) continue;
            verwerkt++;
            voortgang?.Invoke(verwerkt, rijen.Count - 1);
            var regelnummer = verwerkt + 1;

            var rekening = V(kRek).Replace(" ", "").ToUpperInvariant();
            if (!bekend.Contains(rekening))
            {
                onbekend[rekening] = (onbekend.TryGetValue(rekening, out var n) ? n : 0) + 1;
                continue;
            }
            // nog in behandeling of geannuleerd: niet inlezen (een volgende export neemt hem mee als hij afgerond is)
            if (kToestand >= 0 && V(kToestand).Length > 0 && !V(kToestand).Equals("Afgerond", StringComparison.OrdinalIgnoreCase))
            {
                nietAfgerond++;
                continue;
            }

            var datum = DatumUit(V(kBoek));
            if (datum is null) { fouten.Add($"Regel {regelnummer}: '{V(kBoek)}' is geen datum (verwacht: jjjj-mm-dd). Regel overgeslagen."); continue; }

            // af: Gedebiteerd (negatief), bij: Gecrediteerd
            decimal bedrag;
            if (V(kDebet).Length > 0)
            {
                if (!ProbeerGeld(V(kDebet), out var af)) { fouten.Add($"Regel {regelnummer}: '{V(kDebet)}' is geen bedrag. Regel overgeslagen."); continue; }
                bedrag = -Math.Abs(af);
            }
            else if (!ProbeerGeld(V(kCredit), out bedrag)) { fouten.Add($"Regel {regelnummer}: '{V(kCredit)}' is geen bedrag. Regel overgeslagen."); continue; }

            var referentie = Kort(V(kId), 50);

            // ---- staat hij er al? (Identificatie is uniek) ----
            await using (var kijk = new MySqlCommand(
                "SELECT COUNT(*) FROM `banktransacties` WHERE `Rekening` = @r AND `Transactiereferentie` = @ref", cn))
            {
                kijk.Parameters.AddWithValue("@r", rekening);
                kijk.Parameters.AddWithValue("@ref", referentie);
                if (Convert.ToInt64(await kijk.ExecuteScalarAsync()) > 0) { alAanwezig++; continue; }
            }

            var beschrijving = V(kBeschr);
            var communicatie = V(kComm);
            var omschrijving = beschrijving;
            if (communicatie.Length > 0 && !beschrijving.Contains(communicatie, StringComparison.OrdinalIgnoreCase))
                omschrijving = (beschrijving + " " + communicatie).Trim();
            if (omschrijving.Length == 0) omschrijving = V(kType);
            omschrijving = Kort(ZonderDubbeleSpaties(omschrijving.Replace('\'', '_')).Trim(), 200);

            // Type als korte code, zoals de bank dat doet (Code is 5 tekens)
            var code = V(kType).ToLowerInvariant() switch
            {
                var t when t.StartsWith("kosten") => "KOST",
                var t when t.StartsWith("uitgaande") => "UIT",
                var t when t.StartsWith("binnenkomende") => "IN",
                var t when t.Contains("buy") || t.Contains("sell") => "FX",
                var t => Kort(t, 5),
            };

            await using var voeg = new MySqlCommand(
                "INSERT INTO `banktransacties` " +
                "(`Rekening`, `Munt`, `BIC`, `VolgNr`, `Datum`, `RenteDatum`, `Bedrag`, `SomBedrag`, `Saldo na trn`, " +
                " `Tegenrekening`, `NaamTegenpartij`, `NaamUiteindelijkePartij`, `NaamInitierendePartij`, `BICtegenpartij`, " +
                " `Code`, `BatchID`, `Transactiereferentie`, `MachtigingsKenmerk`, `IncassantID`, `Betalingskenmerk`, " +
                " `Omschrijving`, `Pasnummer`, `RedenRetour`, `OorspronkelijkeBedrag`, `OorspronkelijkeMunt`, " +
                " `Importdatum`, `GeimporteerdDoor`, `Opmerking`) VALUES " +
                "(@rekening, @munt, '', 0, @datum, @valuta, @bedrag, @bedrag, NULL, " +
                " '', @tegen, '', '', '', " +
                " @code, @batch, @referentie, '', '', @kenmerk, " +
                " @omschrijving, NULL, '', @oorBedrag, @oorMunt, " +
                " @nu, @door, @opmerking)", cn);
            voeg.Parameters.AddWithValue("@rekening", rekening);
            voeg.Parameters.AddWithValue("@munt", Kort(V(kMunt), 5));
            voeg.Parameters.AddWithValue("@datum", datum.Value);
            voeg.Parameters.AddWithValue("@valuta", (object?)DatumUit(V(kValuta)) ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@bedrag", bedrag);
            voeg.Parameters.AddWithValue("@tegen", Kort(V(kTegen), 50));
            voeg.Parameters.AddWithValue("@code", code);
            voeg.Parameters.AddWithValue("@batch", Kort(V(kIntRef), 30));
            voeg.Parameters.AddWithValue("@referentie", referentie);
            voeg.Parameters.AddWithValue("@kenmerk", Kort(communicatie, 50));
            voeg.Parameters.AddWithValue("@omschrijving", omschrijving);
            voeg.Parameters.AddWithValue("@oorBedrag", Geld(V(kBegin)));
            voeg.Parameters.AddWithValue("@oorMunt", Kort(V(kBeginMunt), 25));
            voeg.Parameters.AddWithValue("@nu", Importdatum());
            voeg.Parameters.AddWithValue("@door", (object?)doorWerknemerId ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@opmerking", Kort(V(kNote), 50));
            try
            {
                await voeg.ExecuteNonQueryAsync();
                toegevoegd++;
            }
            catch (Exception ex)
            {
                fouten.Add($"Regel {regelnummer}: opslaan mislukt — {ex.Message}. De import is gestopt.");
                break;
            }
        }

        foreach (var (rekening, aantal) in onbekend)
            fouten.Insert(0, $"Rekening {rekening} staat niet bij Bankrekeningen: voeg hem daar toe en importeer opnieuw. {aantal} regel(s) overgeslagen.");
        if (nietAfgerond > 0)
            fouten.Add($"{nietAfgerond} regel(s) zijn nog niet afgerond en zijn overgeslagen; een volgende export neemt ze mee.");
        if (fouten.Count > 20)
        {
            var rest = fouten.Count - 20;
            fouten = fouten.Take(20).ToList();
            fouten.Add($"… en nog {rest} vergelijkbare regels.");
        }
        return new(verwerkt, toegevoegd, alAanwezig, fouten);
    }

    // ============================================================
    //  Regels uit de Rabobank-API (RabobankKoppeling)
    // ============================================================
    public async Task<BankImportResultaat> VoegApiRegelsToeAsync(IReadOnlyList<BankRegel> regels, bool alleenKijken)
    {
        var fouten = new List<string>();
        int toegevoegd = 0, alAanwezig = 0;

        await using var cn = await OpenAsync();

        foreach (var r in regels)
        {
            var iban = r.Rekening.Replace(" ", "").ToUpperInvariant();

            await using (var kijk = new MySqlCommand(
                "SELECT COUNT(*) FROM `banktransacties` " +
                " WHERE `Rekening` = @r AND ((@v <> 0 AND `VolgNr` = @v) " +
                "    OR (DATE(`Datum`) = @d AND CAST(`Bedrag` AS DECIMAL(15,2)) = @b " +
                "        AND CAST(`Saldo na trn` AS DECIMAL(15,2)) = @s))", cn))
            {
                kijk.Parameters.AddWithValue("@r", iban);
                kijk.Parameters.AddWithValue("@v", r.Volgnummer);
                kijk.Parameters.AddWithValue("@d", r.Datum.Date);
                kijk.Parameters.AddWithValue("@b", r.Bedrag);
                kijk.Parameters.AddWithValue("@s", r.SaldoNa);
                if (Convert.ToInt64(await kijk.ExecuteScalarAsync()) > 0) { alAanwezig++; continue; }
            }

            if (alleenKijken) { toegevoegd++; continue; }

            // Zelfde opschoning als de CSV-import, zodat de regels niet afwijken.
            string V(string t) => (t ?? "").Replace('\\', '_').Trim();
            var omschrijving = ZonderDubbeleSpaties(V(r.Omschrijving).Replace('\'', '_')).Trim();

            await using var voeg = new MySqlCommand(
                "INSERT INTO `banktransacties` " +
                "(`Rekening`, `Munt`, `BIC`, `VolgNr`, `Datum`, `RenteDatum`, " +
                " `Bedrag`, `SomBedrag`, `Saldo na trn`, " +
                " `Tegenrekening`, `NaamTegenpartij`, `NaamUiteindelijkePartij`, `NaamInitierendePartij`, " +
                " `BICtegenpartij`, `Code`, `BatchID`, `Transactiereferentie`, `MachtigingsKenmerk`, " +
                " `IncassantID`, `Betalingskenmerk`, `Omschrijving`, `Pasnummer`, `RedenRetour`, " +
                " `OorspronkelijkeBedrag`, `OorspronkelijkeMunt`, " +
                " `Importdatum`, `GeimporteerdDoor`, `Opmerking`) VALUES " +
                "(@rekening, @munt, @bic, @volgnr, @datum, @rente, " +
                " @bedrag, @bedrag, @saldo, " +
                " @tegen, @naamTegen, @naamUit, @naamInit, " +
                " @bicTegen, @code, @batch, @referentie, @machtiging, " +
                " @incassant, @kenmerk, @omschrijving, @pas, @retour, " +
                " @oorBedrag, @oorMunt, " +
                " @nu, NULL, @opmerking)", cn);

            voeg.Parameters.AddWithValue("@rekening", iban);
            voeg.Parameters.AddWithValue("@munt", V(r.Munt));
            voeg.Parameters.AddWithValue("@bic", V(r.Bic));
            voeg.Parameters.AddWithValue("@volgnr", r.Volgnummer);
            voeg.Parameters.AddWithValue("@datum", r.Datum.Date);
            voeg.Parameters.AddWithValue("@rente", (object?)r.Rentedatum?.Date ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@bedrag", r.Bedrag);
            voeg.Parameters.AddWithValue("@saldo", r.SaldoNa);

            voeg.Parameters.AddWithValue("@tegen", Kort(V(r.Tegenrekening), 40));
            voeg.Parameters.AddWithValue("@naamTegen", Kort(V(r.NaamTegenpartij), 50));
            voeg.Parameters.AddWithValue("@naamUit", Kort(V(r.NaamUiteindelijkePartij), 50));
            voeg.Parameters.AddWithValue("@naamInit", Kort(V(r.NaamInitierendePartij), 50));
            voeg.Parameters.AddWithValue("@bicTegen", Kort(V(r.BicTegenpartij), 20));
            voeg.Parameters.AddWithValue("@code", Kort(V(r.Code), 5));
            voeg.Parameters.AddWithValue("@batch", Kort(V(r.BatchId), 30));
            voeg.Parameters.AddWithValue("@referentie", Kort(V(r.Referentie), 50));
            voeg.Parameters.AddWithValue("@machtiging", Kort(V(r.Machtiging), 50));
            voeg.Parameters.AddWithValue("@incassant", Kort(V(r.Incassant), 50));
            voeg.Parameters.AddWithValue("@kenmerk", Kort(V(r.Betalingskenmerk), 50));

            voeg.Parameters.AddWithValue("@omschrijving", omschrijving);
            voeg.Parameters.AddWithValue("@pas", (object?)PasnummerUit(omschrijving) ?? DBNull.Value);
            voeg.Parameters.AddWithValue("@retour", V(r.RedenRetour));
            voeg.Parameters.AddWithValue("@oorBedrag", r.OorspronkelijkBedrag);
            voeg.Parameters.AddWithValue("@oorMunt", V(r.OorspronkelijkeMunt));

            voeg.Parameters.AddWithValue("@nu", Importdatum());
            voeg.Parameters.AddWithValue("@opmerking", Kort(r.Opmerking ?? "", 50));

            try
            {
                await voeg.ExecuteNonQueryAsync();
                toegevoegd++;
            }
            catch (Exception ex)
            {
                fouten.Add($"{iban} {r.Datum:dd-MM-yyyy} {r.Bedrag}: opslaan mislukt — {ex.Message}. Gestopt.");
                break;
            }
        }

        return new(regels.Count, toegevoegd, alAanwezig, fouten);
    }

    // ============================================================
    //  Beheer: rekeningen en wie ze mag zien (Access-formulier Bankrekeningen)
    // ============================================================
    private static bool _soortKolom;      // alleen "ja" onthouden: het script kan later nog gedraaid worden

    private static async Task<bool> SoortKolomAsync(MySqlConnection cn)
    {
        if (_soortKolom) return true;
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() " +
            "   AND TABLE_NAME = 'Bankrekeningen' AND COLUMN_NAME IN ('Soort', 'AfgerekendVia')", cn);
        _soortKolom = Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 2;
        return _soortKolom;
    }

    public async Task<bool> SoortKolomAsync()
    {
        await using var cn = await OpenAsync();
        return await SoortKolomAsync(cn);
    }

    public async Task<List<BankrekeningBeheer>> BeheerLijstAsync()
    {
        var lijst = new List<BankrekeningBeheer>();
        await using var cn = await OpenAsync();
        await using (var cmd = new MySqlCommand(
            "SELECT b.`Bankrekeningen_id`, COALESCE(b.`Rekeningnummer`, ''), COALESCE(b.`OmschrijvingRekening`, ''), " +
            "       b.`BVid`, COALESCE(r.`Afkorting`, r.`name`, ''), " +
            "       (SELECT COUNT(*) FROM `banktransacties` t WHERE t.`Rekening` = REPLACE(b.`Rekeningnummer`, ' ', '')), " +
            "       (SELECT COUNT(*) FROM `Passen` p WHERE p.`BankrekeningID` = b.`Bankrekeningen_id`), " +
            "       (SELECT COUNT(*) FROM `BankReferentieNegeren` n WHERE n.`BankrekeningID` = b.`Bankrekeningen_id`), " +
            (await SoortKolomAsync(cn) ? "COALESCE(b.`Soort`, 0), COALESCE(b.`AfgerekendVia`, '') " : "0, '' ") +
            "  FROM `Bankrekeningen` b LEFT JOIN `Relations` r ON r.`id_supplier` = b.`BVid` " +
            " ORDER BY b.`OmschrijvingRekening`, b.`Rekeningnummer`", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                lijst.Add(new BankrekeningBeheer
                {
                    Id = rd.GetInt32(0),
                    Nummer = rd.GetString(1),
                    Omschrijving = rd.GetString(2),
                    BvId = rd.IsDBNull(3) ? null : rd.GetInt32(3),
                    Bv = rd.GetString(4),
                    Transacties = Convert.ToInt32(rd.GetValue(5)),
                    Passen = Convert.ToInt32(rd.GetValue(6)),
                    Negeren = Convert.ToInt32(rd.GetValue(7)),
                    Creditcard = Convert.ToInt32(rd.GetValue(8)) == 1,
                    AfgerekendVia = rd.GetString(9),
                });

        await using (var cmd = new MySqlCommand(
            "SELECT `BankrekeningID`, `WerknemerID` FROM `BankRekeningRechten` " +
            " WHERE `BankrekeningID` IS NOT NULL AND `WerknemerID` IS NOT NULL", cn))
        await using (var rd = await cmd.ExecuteReaderAsync())
            while (await rd.ReadAsync())
                lijst.FirstOrDefault(x => x.Id == rd.GetInt32(0))?.Rechten.Add(rd.GetInt32(1));

        return lijst;
    }

    public async Task<List<(int Id, string Naam)>> WerkmaatschappijenAsync()
    {
        var lijst = new List<(int, string)>();
        await using var cn = await OpenAsync();
        var opg = await BvOpgeheven.KolomAsync(cn);
        await using var cmd = new MySqlCommand(
            $"SELECT `id_supplier`, {BvOpgeheven.Naam(opg)} FROM `Relations` " +
            $" WHERE COALESCE(`Werkmaatschappij`, 0) <> 0 ORDER BY {BvOpgeheven.Achteraan(opg)}`name`", cn);
        await using var rd = await cmd.ExecuteReaderAsync();
        while (await rd.ReadAsync()) lijst.Add((rd.GetInt32(0), rd.GetString(1)));
        return lijst;
    }

    public async Task<int> BewaarRekeningAsync(BankrekeningBeheer rekening)
    {
        var nummer = rekening.Nummer.Replace(" ", "").ToUpperInvariant();
        await using var cn = await OpenAsync();
        var soort = await SoortKolomAsync(cn);
        await using var cmd = new MySqlCommand(rekening.Id == 0
            ? (soort ? "INSERT INTO `Bankrekeningen` (`Rekeningnummer`, `OmschrijvingRekening`, `BVid`, `Soort`, `AfgerekendVia`) VALUES (@n, @o, @bv, @s, @via); SELECT LAST_INSERT_ID();"
                     : "INSERT INTO `Bankrekeningen` (`Rekeningnummer`, `OmschrijvingRekening`, `BVid`) VALUES (@n, @o, @bv); SELECT LAST_INSERT_ID();")
            : "UPDATE `Bankrekeningen` SET `Rekeningnummer` = @n, `OmschrijvingRekening` = @o, `BVid` = @bv " +
              (soort ? ", `Soort` = @s, `AfgerekendVia` = @via " : "") +
              " WHERE `Bankrekeningen_id` = @id; SELECT @id;", cn);
        cmd.Parameters.AddWithValue("@s", rekening.Creditcard ? 1 : 0);
        cmd.Parameters.AddWithValue("@via", rekening.Creditcard && rekening.AfgerekendVia.Length > 0 ? (object)Kort(rekening.AfgerekendVia, 34) : DBNull.Value);
        cmd.Parameters.AddWithValue("@n", Kort(nummer, 25));
        cmd.Parameters.AddWithValue("@o", Kort(rekening.Omschrijving.Trim(), 45));
        cmd.Parameters.AddWithValue("@bv", (object?)rekening.BvId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@id", rekening.Id);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    public async Task WisRekeningAsync(int id)
    {
        await using var cn = await OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        await using (var cmd = new MySqlCommand(
            "DELETE FROM `BankRekeningRechten` WHERE `BankrekeningID` = @id", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }
        await using (var cmd = new MySqlCommand(
            "DELETE FROM `Bankrekeningen` WHERE `Bankrekeningen_id` = @id", cn, tx))
        {
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();     // faalt op de sleutels als er passen of negeerregels aan hangen
        }
        await tx.CommitAsync();
    }

    public async Task ZetRechtAsync(int rekeningId, int werknemerId, bool aan)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(aan
            ? "INSERT INTO `BankRekeningRechten` (`BankrekeningID`, `WerknemerID`) " +
              "SELECT @r, @w FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `BankRekeningRechten` " +
              "  WHERE `BankrekeningID` = @r AND `WerknemerID` = @w)"
            : "DELETE FROM `BankRekeningRechten` WHERE `BankrekeningID` = @r AND `WerknemerID` = @w", cn);
        cmd.Parameters.AddWithValue("@r", rekeningId);
        cmd.Parameters.AddWithValue("@w", werknemerId);
        await cmd.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------
    //  hulpjes voor de import
    // ------------------------------------------------------------

    /// <summary>
    /// Leest CSV met aanhalingstekens netjes uit: een komma bínnen aanhalingstekens
    /// splitst niet, en "" binnen een veld is één aanhalingsteken. Access loste dit
    /// op met een truc (","  vervangen door "#"); dit is de nette versie.
    /// </summary>
    private static List<string[]> LeesCsv(string tekst) => LeesCsv(tekst, ',');

    /// <summary>
    /// Komma (Rabobank) of puntkomma (iBanFirst): wat het vaakst voorkomt in de kopregel, buiten aanhalingstekens.
    /// </summary>
    private static char Scheidingsteken(string tekst)
    {
        int komma = 0, puntkomma = 0;
        var binnen = false;
        foreach (var c in tekst)
        {
            if (c == '"') binnen = !binnen;
            else if (binnen) continue;
            else if (c == '\n') break;
            else if (c == ',') komma++;
            else if (c == ';') puntkomma++;
        }
        return puntkomma > komma ? ';' : ',';
    }

    private static List<string[]> LeesCsv(string tekst, char scheiding)
    {
        var rijen = new List<string[]>();
        var velden = new List<string>();
        var veld = new System.Text.StringBuilder();
        var binnen = false;

        void EindeVeld() { velden.Add(veld.ToString()); veld.Clear(); }
        void EindeRegel()
        {
            EindeVeld();
            if (velden.Count > 1 || velden[0].Length > 0) rijen.Add(velden.ToArray());
            velden.Clear();
        }

        for (var i = 0; i < tekst.Length; i++)
        {
            var c = tekst[i];
            if (binnen)
            {
                if (c == '"')
                {
                    if (i + 1 < tekst.Length && tekst[i + 1] == '"') { veld.Append('"'); i++; }
                    else binnen = false;
                }
                else veld.Append(c);
            }
            else if (c == '"') binnen = true;
            else if (c == scheiding) EindeVeld();
            else if (c == '\n') EindeRegel();
            else if (c != '\r') veld.Append(c);
        }
        if (veld.Length > 0 || velden.Count > 0) EindeRegel();

        // Eindigt het bestand midden in een aanhalingsteken, dan is de rest van de
        // regels in dat ene veld opgeslokt. Dat mag nooit stil voorbijgaan.
        if (binnen)
            throw new FormatException(
                "Het bestand eindigt in een niet-gesloten aanhalingsteken; het is " +
                "waarschijnlijk afgebroken bij het downloaden.");

        return rijen;
    }

    /// <summary>De officiële IBAN-controle (deelbaarheid door 97).</summary>
    private static bool IbanKlopt(string iban)
    {
        iban = iban.Replace(" ", "").ToUpperInvariant();
        if (iban.Length is < 15 or > 34) return false;

        var omgezet = iban[4..] + iban[..4];
        var rest = 0;
        foreach (var c in omgezet)
        {
            int w;
            if (char.IsAsciiDigit(c)) w = c - '0';
            else if (c is >= 'A' and <= 'Z') w = c - 'A' + 10;
            else return false;
            rest = w < 10 ? (rest * 10 + w) % 97 : (rest * 100 + w) % 97;
        }
        return rest == 1;
    }

    /// <summary>De bank schrijft datums als 2026-08-17.</summary>
    private static DateTime? DatumUit(string tekst)
        => DateTime.TryParseExact(tekst, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                                  System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    /// <summary>
    /// Bedragen komen als "+12,50", maar oudere of afwijkende exports schrijven
    /// "1.234,56" of "1,234.56". Het láátste scheidingsteken is het decimaalteken;
    /// de rest is duizendtal-opsmuk. Onleesbaar = false, nooit stilletjes nul.
    /// </summary>
    private static bool ProbeerGeld(string tekst, out decimal waarde)
    {
        waarde = 0m;
        var s = tekst.Trim().Replace(" ", "").Replace("\u00a0", "");   // ook de harde spatie
        if (s.Length == 0) return true;    // een leeg veld is gewoon nul, net als in Access

        int komma = s.LastIndexOf(','), punt = s.LastIndexOf('.');
        if (komma >= 0 && punt >= 0)
            s = komma > punt ? s.Replace(".", "").Replace(',', '.')   // 1.234,56
                             : s.Replace(",", "");                     // 1,234.56
        else if (komma >= 0) s = s.Replace(',', '.');

        return decimal.TryParse(s,
            System.Globalization.NumberStyles.AllowLeadingSign |
            System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture, out waarde);
    }

    /// <summary>Als ProbeerGeld, maar mild: onleesbaar wordt nul (voor bijzaakvelden).</summary>
    private static decimal Geld(string tekst) => ProbeerGeld(tekst, out var v) ? v : 0m;

    private static string Kort(string tekst, int lengte)
        => tekst.Length <= lengte ? tekst : tekst[..lengte].Trim();

    /// <summary>
    /// banktransacties.Importdatum is tekst (VARCHAR 25) zoals Access hem schreef: "9-11-2026 09:14:05". Een DateTime als
    /// parameter werd "2026-11-11 16:05:12.123456" (26 tekens) en gaf "Data too long for column 'Importdatum'"
    /// (melding gebruiker 11-11-2026, eerste creditcard-import).
    /// </summary>
    private static string Importdatum()
        => DateTime.Now.ToString("d-M-yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    private static string ZonderDubbeleSpaties(string tekst)
    {
        while (tekst.Contains("  ")) tekst = tekst.Replace("  ", " ");
        return tekst;
    }

    /// <summary>
    /// Haalt het pasnummer uit de omschrijving: de cijfers direct na 'PASNR.'.
    /// Zo weet het pasfilter in het overzicht wie er gepind heeft.
    /// </summary>
    private static int? PasnummerUit(string omschrijving)
    {
        var p = omschrijving.IndexOf("PASNR.", StringComparison.OrdinalIgnoreCase);
        if (p < 0) return null;

        var i = p + 6;
        while (i < omschrijving.Length && omschrijving[i] == ' ') i++;

        var cijfers = new System.Text.StringBuilder();
        while (i < omschrijving.Length && char.IsAsciiDigit(omschrijving[i]) && cijfers.Length < 3)
            cijfers.Append(omschrijving[i++]);

        return cijfers.Length > 0 ? int.Parse(cijfers.ToString()) : null;
    }
}
