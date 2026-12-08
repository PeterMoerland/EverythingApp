using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>
/// Onderhoud: de kostprijs van alle artikelen gelijkzetten met de hoogste leveranciersprijs (wens Peter 8-12-2026,
/// alleen Directie). Dezelfde regel als de knop Kostprijs bijwerken bij een artikel (Access: UpdatePartVerkoopPrijs en
/// de bulkversie "Auto update max", laatst gedraaid 9-8-2022):
///   kostprijs = de hoogste prijs per stuk na korting over de leveranciers (afgekapt op 3 decimalen),
///   verkoopprijs project = kostprijs × (1 + toeslag/100), toeslag uit General_settings,
///   beide in ArtikelPrijsHistory (prijstype 0 en 1).
/// Samenstellingen doen niet mee (die rekenen hun prijs uit de stuklijst), artikelen zonder leverancier ook niet.
/// </summary>
public class PrijzenBijwerken
{
    private readonly string? _cs;
    public PrijzenBijwerken(IConfiguration config) => _cs = config.GetConnectionString("MDE");

    public bool Beschikbaar => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    /// <summary>Meer dan zoveel keer hoger of lager = opvallend; meestal een fout in de verpakkingseenheid.</summary>
    public const decimal OpvallendFactor = 3m;

    public enum Soort { Hoger, Lager, Nieuw, Opvallend }

    /// <summary>Een artikel waarvan de kostprijs zou veranderen, met de leverancier die de hoogste prijs heeft.</summary>
    public sealed record Regel(int ArtikelId, string Code, string Omschrijving, bool Maakdeel, decimal Nu, decimal Nieuw,
                               string Leverancier, string VerpakkingsEenheid, decimal StuksPerVe, decimal PrijsPerVe,
                               decimal Korting, int Leveranciers, DateTime? LaatstGewijzigd)
    {
        public decimal Verschil => Nieuw - Nu;
        public decimal? Procent => Nu == 0 ? null : Math.Round((Nieuw - Nu) / Nu * 100m, 1);
        public Soort Soort =>
            Nu <= 0 ? Soort.Nieuw
            : Nieuw > Nu * OpvallendFactor || Nieuw * OpvallendFactor < Nu ? Soort.Opvallend
            : Nieuw > Nu ? Soort.Hoger : Soort.Lager;
    }

    public sealed record Overzicht(List<Regel> Regels, int Ongewijzigd, int ZonderPrijs, decimal Toeslag);

    public sealed record Uitkomst(int Bijgewerkt, List<(Regel Regel, string Reden)> Overgeslagen);

    /// <summary>Alle artikelen met een leveranciersprijs waarvan de kostprijs zou veranderen.</summary>
    public async Task<Overzicht> OverzichtAsync()
    {
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        var toeslag = await ToeslagAsync(cn);

        var regels = new List<Regel>();
        int ongewijzigd = 0, zonderPrijs = 0;
        await using (var cmd = new MySqlCommand(
            // per leverancier de prijs per stuk na korting, zoals ArtikelLeverancier.PrijsPerStuk en HoogsteInkoop
            "WITH p AS ( " +
            "  SELECT s.`ArtikelID`, s.`SupplierID`, COALESCE(s.`VerpakkingsEenheid`, '') ve, COALESCE(s.`StuksPerVE`, 0) stuks, " +
            "         COALESCE(s.`PrijsPerVE`, 0) prijs, COALESCE(s.`Korting`, 0) korting, " +
            "         TRUNCATE((CASE WHEN COALESCE(s.`StuksPerVE`, 0) = 0 THEN COALESCE(s.`PrijsPerVE`, 0) " +
            "                        ELSE COALESCE(s.`PrijsPerVE`, 0) / s.`StuksPerVE` END) * (1 - COALESCE(s.`Korting`, 0)), 3) stuksprijs " +
            "    FROM `ArtikelSupplier` s WHERE s.`SupplierID` <> 0), " +
            "r AS (SELECT p.*, ROW_NUMBER() OVER (PARTITION BY p.`ArtikelID` ORDER BY p.stuksprijs DESC, p.`SupplierID`) rn, " +
            "             COUNT(*) OVER (PARTITION BY p.`ArtikelID`) n FROM p), " +
            "h AS (SELECT `ArtikelID`, MAX(`AanpassingOp`) op FROM `ArtikelPrijsHistory` WHERE `PrijsType` = 0 GROUP BY `ArtikelID`) " +
            "SELECT a.`ArtikelID`, COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), COALESCE(a.`Maakdeel`, 0), " +
            "       COALESCE(a.`VastgesteldeKostprijs`, 0), r.stuksprijs, COALESCE(l.`name`, CONCAT('#', r.`SupplierID`)), " +
            "       r.ve, r.stuks, r.prijs, r.korting, r.n, h.op " +
            "  FROM r JOIN `Artikelen` a ON a.`ArtikelID` = r.`ArtikelID` " +
            "  LEFT JOIN `Relations` l ON l.`id_supplier` = r.`SupplierID` " +
            "  LEFT JOIN h ON h.`ArtikelID` = a.`ArtikelID` " +
            " WHERE r.rn = 1 AND COALESCE(a.`Samenstelling`, 0) = 0", cn))
        {
            cmd.CommandTimeout = 120;
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var nieuw = Convert.ToDecimal(r.GetValue(5));
                var nu = Math.Round(Convert.ToDecimal(r.GetValue(4)), 4);
                if (nieuw <= 0) { zonderPrijs++; continue; }
                // minder dan een halve cent verschil (afronding op 3 tegen 4 decimalen) telt als gelijk
                if (Math.Abs(nieuw - nu) < 0.005m) { ongewijzigd++; continue; }
                regels.Add(new Regel(r.GetInt32(0), r.GetString(1), r.GetString(2), Convert.ToInt64(r.GetValue(3)) != 0, nu, nieuw,
                                     Convert.ToString(r.GetValue(6)) ?? "", Convert.ToString(r.GetValue(7)) ?? "",
                                     Convert.ToDecimal(r.GetValue(8)), Convert.ToDecimal(r.GetValue(9)), Convert.ToDecimal(r.GetValue(10)),
                                     Convert.ToInt32(r.GetValue(11)), r.IsDBNull(12) ? null : r.GetDateTime(12)));
            }
        }
        return new Overzicht(regels, ongewijzigd, zonderPrijs, toeslag);
    }

    /// <summary>
    /// De gekozen regels bijwerken: kostprijs, verkoopprijs project en twee regels prijshistorie per artikel. Een artikel
    /// waarvan de kostprijs intussen door iemand anders is gewijzigd, wordt overgeslagen. In blokken van 200, elk blok in
    /// een eigen transactie; <paramref name="voortgang"/> krijgt het aantal verwerkte regels.
    /// </summary>
    public async Task<Uitkomst> BijwerkenAsync(IReadOnlyList<Regel> regels, int? door, Action<int>? voortgang = null)
    {
        var overgeslagen = new List<(Regel, string)>();
        var bijgewerkt = 0;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        var toeslag = await ToeslagAsync(cn);
        if (toeslag <= 0) throw new InvalidOperationException("De toeslag inkoop/verkoop is niet ingesteld (Beheer ▸ Algemene instellingen); er is niets bijgewerkt.");

        for (var start = 0; start < regels.Count; start += 200)
        {
            await using var tx = await cn.BeginTransactionAsync();
            foreach (var regel in regels.Skip(start).Take(200))
            {
                var verkoop = Math.Round(regel.Nieuw * (1 + toeslag / 100m), 2);
                await using (var upd = new MySqlCommand(
                    "UPDATE `Artikelen` SET `VastgesteldeKostprijs` = @k, `Verkoopprijs project` = @v " +
                    " WHERE `ArtikelID` = @a AND ABS(COALESCE(`VastgesteldeKostprijs`, 0) - @oud) < 0.0005", cn, tx))
                {
                    upd.Parameters.AddWithValue("@k", (double)regel.Nieuw);
                    upd.Parameters.AddWithValue("@v", (double)verkoop);
                    upd.Parameters.AddWithValue("@a", regel.ArtikelId);
                    upd.Parameters.AddWithValue("@oud", (double)regel.Nu);
                    if (await upd.ExecuteNonQueryAsync() != 1)
                    {
                        overgeslagen.Add((regel, "de kostprijs is intussen gewijzigd"));
                        continue;
                    }
                }
                var lev = regel.Leverancier.Length > 60 ? regel.Leverancier[..60] : regel.Leverancier;
                await Log(regel.ArtikelId, regel.Nieuw, $"Bulk update max ({lev})", 0);
                await Log(regel.ArtikelId, verkoop, $"Bulk Inkoop + toeslag ({lev})", 1);
                bijgewerkt++;
            }
            await tx.CommitAsync();
            voortgang?.Invoke(Math.Min(start + 200, regels.Count));

            async Task Log(int artikel, decimal prijs, string opmerking, int type)
            {
                await using var log = new MySqlCommand(
                    "INSERT INTO `ArtikelPrijsHistory` (`ArtikelID`, `Kostprijs`, `AanpassingOp`, `AanpassingDoor`, `Opmerking`, `PrijsType`) " +
                    "VALUES (@a, @p, NOW(), @d, @o, @t)", cn, tx);
                log.Parameters.AddWithValue("@a", artikel);
                log.Parameters.AddWithValue("@p", (double)Math.Round(prijs, 4));
                log.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                log.Parameters.AddWithValue("@o", opmerking);
                log.Parameters.AddWithValue("@t", type);
                await log.ExecuteNonQueryAsync();
            }
        }
        return new Uitkomst(bijgewerkt, overgeslagen);
    }

    private static async Task<decimal> ToeslagAsync(MySqlConnection cn)
    {
        await using var cmd = new MySqlCommand("SELECT `ToeslagInkoopVerkoop` FROM `General_settings` ORDER BY `SettingsID` LIMIT 1", cn);
        var res = await cmd.ExecuteScalarAsync();
        return res is null or DBNull ? 0 : Convert.ToDecimal(res);
    }
}
