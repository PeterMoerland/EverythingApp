using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Marge voor één klant in een periode (tabel KlantMarges).</summary>
public sealed class KlantMarge
{
    public int Id { get; set; }
    public int KlantId { get; set; }
    public DateOnly? Van { get; set; }
    public DateOnly? Tot { get; set; }
    public decimal Marge { get; set; }
    public string Opmerking { get; set; } = "";

    public bool GeldigOp(DateOnly d) => (Van is null || Van <= d) && (Tot is null || Tot >= d);
}

/// <summary>Een afgesproken prijs van een artikel voor een klant (tabel KlantPrijsafspraken), met de gegevens van nu erbij.</summary>
public sealed class Prijsafspraak
{
    public int Id { get; set; }
    public int KlantId { get; set; }
    public int ArtikelId { get; set; }
    public decimal Prijs { get; set; }
    /// <summary>De kostprijs van het artikel toen de prijs werd vastgelegd.</summary>
    public decimal InkoopBijAfspraak { get; set; }
    /// <summary>Wat de app toen voorstelde; null bij een afspraak die er al was.</summary>
    public decimal? BerekendBijAfspraak { get; set; }
    public DateOnly? Van { get; set; }
    public DateOnly? Tot { get; set; }
    public string Opmerking { get; set; } = "";
    public DateTime? Gewijzigd { get; set; }

    // ---- erbij gelezen, niet bewaard ----
    public string Code { get; set; } = "";
    public string Omschrijving { get; set; } = "";
    public string OmschrijvingEn { get; set; } = "";
    public string KlantNaam { get; set; } = "";
    /// <summary>De vastgestelde kostprijs van het artikel nu.</summary>
    public decimal KostNu { get; set; }

    public bool GeldigOp(DateOnly d) => (Van is null || Van <= d) && (Tot is null || Tot >= d);

    /// <summary>De inkoop is gestegen sinds de afspraak (meer dan een tiende cent).</summary>
    public bool Verouderd => KostNu > InkoopBijAfspraak + 0.001m;

    /// <summary>Hoeveel procent de inkoop gestegen (of gedaald) is sinds de afspraak; null zonder inkoop bij de afspraak.</summary>
    public decimal? InkoopVerschilProcent
        => InkoopBijAfspraak <= 0 ? null : Math.Round((KostNu - InkoopBijAfspraak) / InkoopBijAfspraak * 100m, 1);
}

/// <summary>De prijs van een artikel voor een klant en waar hij vandaan komt.</summary>
public sealed record KlantPrijs(
    decimal Prijs,
    KlantPrijsBron Bron,
    Prijsafspraak? Afspraak,
    decimal Kost,
    decimal Berekend,
    decimal? Overhead,
    decimal Marge,
    KlantMarge? KlantMarge,
    ToeslagOpbouw Opbouw)
{
    public string BronTekst => Bron switch
    {
        KlantPrijsBron.Afspraak => "prijsafspraak met deze klant",
        KlantPrijsBron.KlantMarge => $"berekend met de marge van deze klant ({ToeslagOpbouw.Procent(Marge)})",
        _ => Opbouw.Gesplitst ? $"berekend met de algemene marge ({ToeslagOpbouw.Procent(Marge)})"
                              : $"berekend met de algemene toeslag ({ToeslagOpbouw.Procent(Opbouw.Totaal)})",
    };

    /// <summary>De marge die bij de afgesproken prijs overblijft boven kostprijs + overhead, in procenten.</summary>
    public decimal? MargeBijPrijs
    {
        get
        {
            var basis = Kost * (1 + (Overhead ?? 0) / 100m);
            return basis <= 0 ? null : Math.Round((Prijs / basis - 1) * 100m, 1);
        }
    }
}

public enum KlantPrijsBron { Afspraak, KlantMarge, Algemeen }

/// <summary>Een klant in de lijst van het scherm Prijsafspraken, met tellers voor wat er met hem is afgesproken.</summary>
public sealed record KlantMetAfspraken(int Id, string Naam, int Producten, int Verouderd, decimal? MargeNu, int Tarieven, DateOnly? TariefTot, bool TariefOpen)
{
    /// <summary>Er loopt nog iets: producten, een marge van vandaag, of een tariefafspraak zonder einde of met een einde vanaf vandaag.</summary>
    public bool Lopend => Producten > 0 || MargeNu is not null || TariefOpen || (TariefTot is DateOnly t && t >= Prijsafspraken.Vandaag);
}

/// <summary>
/// Prijsafspraken met klanten (verzoek Peter, 9-12-2026): een marge per klant per periode (KlantMarges) en een lijst
/// artikelen met een afgesproken prijs (KlantPrijsafspraken), script KlantPrijsafspraken_MariaDB.sql.
/// Prijs voor een klant = afspraak die vandaag geldt, anders kostprijs × (1 + overhead) × (1 + marge van de klant),
/// anders met de algemene marge (ToeslagOpbouw). Bij het vastleggen van een afspraak wordt de kostprijs van dat moment
/// bewaard; is de kostprijs nu hoger, dan is de afspraak verouderd.
/// </summary>
public class Prijsafspraken
{
    private readonly string? _cs;
    private bool? _tabellen;

    public Prijsafspraken(IConfiguration config) => _cs = config.GetConnectionString("MDE");

    public bool Beschikbaar => !string.IsNullOrWhiteSpace(_cs) && !_cs!.Contains("REPLACE_");

    private async Task<MySqlConnection> OpenAsync()
    {
        var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return cn;
    }

    /// <summary>Zijn KlantMarges en KlantPrijsafspraken er (script gedraaid)? Pas onthouden als het zo is.</summary>
    public async Task<bool> TabellenAanwezigAsync()
    {
        if (_tabellen == true) return true;
        if (!Beschikbaar) return false;
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() " +
                "   AND TABLE_NAME IN ('KlantMarges', 'KlantPrijsafspraken')", cn);
            var ja = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 2;
            if (ja) _tabellen = true;
            return ja;
        }
        catch { return false; }
    }

    public static DateOnly Vandaag => DateOnly.FromDateTime(DateTime.Today);

    private static object Dat(DateOnly? d) => d is null ? DBNull.Value : d.Value.ToDateTime(TimeOnly.MinValue);
    private static DateOnly? LeesDat(MySqlDataReader r, int i) => r.IsDBNull(i) ? null : DateOnly.FromDateTime(r.GetDateTime(i));
    private static string Kort(string? s, int max)
    {
        var t = (s ?? "").Trim();
        return t.Length > max ? t[..max] : t;
    }

    // ============================================================
    //  Klanten met afspraken (scherm Relaties ▸ Prijsafspraken, 9-12-2026)
    // ============================================================

    /// <summary>
    /// Alle relaties met een tariefafspraak, een eigen marge of prijsafspraken, op naam, met tellers. Zonder de tabellen
    /// KlantMarges/KlantPrijsafspraken alleen de tariefafspraken.
    /// </summary>
    public async Task<List<KlantMetAfspraken>> KlantenMetAfsprakenAsync()
    {
        var lijst = new List<KlantMetAfspraken>();
        var nieuw = await TabellenAanwezigAsync();
        await using var cn = await OpenAsync();
        var sql =
            "SELECT r.`id_supplier`, COALESCE(r.`name`, ''), " +
            (nieuw
                ? "  (SELECT COUNT(*) FROM `KlantPrijsafspraken` p WHERE p.`RelatieID` = r.`id_supplier` AND (p.`GeldigTot` IS NULL OR p.`GeldigTot` >= CURDATE())), " +
                  "  (SELECT COUNT(*) FROM `KlantPrijsafspraken` p JOIN `Artikelen` a ON a.`ArtikelID` = p.`ArtikelID` " +
                  "    WHERE p.`RelatieID` = r.`id_supplier` AND (p.`GeldigTot` IS NULL OR p.`GeldigTot` >= CURDATE()) " +
                  "      AND COALESCE(a.`VastgesteldeKostprijs`, 0) > p.`InkoopBijAfspraak` + 0.001), " +
                  "  (SELECT m.`MargePercentage` FROM `KlantMarges` m WHERE m.`RelatieID` = r.`id_supplier` " +
                  "    AND (m.`GeldigVan` IS NULL OR m.`GeldigVan` <= CURDATE()) AND (m.`GeldigTot` IS NULL OR m.`GeldigTot` >= CURDATE()) " +
                  "    ORDER BY m.`GeldigVan` DESC, m.`KlantMargeID` DESC LIMIT 1), "
                : "  0, 0, NULL, ") +
            "  (SELECT COUNT(*) FROM `Tariefafspraken` t WHERE t.`Relation-id` = r.`id_supplier`), " +
            "  (SELECT MAX(t.`Geldigheid stop`) FROM `Tariefafspraken` t WHERE t.`Relation-id` = r.`id_supplier`), " +
            "  (SELECT COUNT(*) FROM `Tariefafspraken` t WHERE t.`Relation-id` = r.`id_supplier` AND t.`Geldigheid stop` IS NULL) " +
            "  FROM `Relations` r " +
            " WHERE r.`id_supplier` IN (SELECT `Relation-id` FROM `Tariefafspraken` WHERE `Relation-id` IS NOT NULL" +
            (nieuw ? " UNION SELECT `RelatieID` FROM `KlantPrijsafspraken` UNION SELECT `RelatieID` FROM `KlantMarges`" : "") + ") " +
            " ORDER BY r.`name`";
        await using var cmd = new MySqlCommand(sql, cn);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new KlantMetAfspraken(r.GetInt32(0), r.GetString(1), Convert.ToInt32(r.GetValue(2)), Convert.ToInt32(r.GetValue(3)),
                                            r.IsDBNull(4) ? null : Convert.ToDecimal(r.GetValue(4)), Convert.ToInt32(r.GetValue(5)),
                                            r.IsDBNull(6) ? null : DateOnly.FromDateTime(Convert.ToDateTime(r.GetValue(6))),
                                            Convert.ToInt32(r.GetValue(7)) > 0));
        return lijst;
    }

    // ============================================================
    //  Marge per klant
    // ============================================================
    public async Task<List<KlantMarge>> MargesAsync(int klantId)
    {
        var lijst = new List<KlantMarge>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT `KlantMargeID`, `RelatieID`, `GeldigVan`, `GeldigTot`, `MargePercentage`, `Opmerking` " +
            "  FROM `KlantMarges` WHERE `RelatieID` = @k ORDER BY `GeldigVan` IS NULL, `GeldigVan` DESC, `KlantMargeID` DESC", cn);
        cmd.Parameters.AddWithValue("@k", klantId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lijst.Add(new KlantMarge
            {
                Id = r.GetInt32(0), KlantId = r.GetInt32(1), Van = LeesDat(r, 2), Tot = LeesDat(r, 3),
                Marge = r.GetDecimal(4), Opmerking = r.GetString(5),
            });
        return lijst;
    }

    /// <summary>De marge van de klant die op deze dag geldt (bij overlap de laatst begonnen periode).</summary>
    public static KlantMarge? MargeOp(IEnumerable<KlantMarge> marges, DateOnly dag)
        => marges.Where(m => m.GeldigOp(dag)).OrderByDescending(m => m.Van ?? DateOnly.MinValue).ThenByDescending(m => m.Id).FirstOrDefault();

    public async Task<int> BewaarMargeAsync(KlantMarge m, int? door)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(m.Id == 0
            ? "INSERT INTO `KlantMarges` (`RelatieID`, `GeldigVan`, `GeldigTot`, `MargePercentage`, `Opmerking`, `AangemaaktDoor`, `AangemaaktOp`) " +
              "VALUES (@k, @van, @tot, @m, @o, @door, NOW())"
            : "UPDATE `KlantMarges` SET `GeldigVan` = @van, `GeldigTot` = @tot, `MargePercentage` = @m, `Opmerking` = @o, " +
              "       `GewijzigdDoor` = @door, `GewijzigdOp` = NOW() WHERE `KlantMargeID` = @id AND `RelatieID` = @k", cn);
        cmd.Parameters.AddWithValue("@k", m.KlantId);
        cmd.Parameters.AddWithValue("@van", Dat(m.Van));
        cmd.Parameters.AddWithValue("@tot", Dat(m.Tot));
        cmd.Parameters.AddWithValue("@m", m.Marge);
        cmd.Parameters.AddWithValue("@o", Kort(m.Opmerking, 200));
        cmd.Parameters.AddWithValue("@door", door is int d ? d : DBNull.Value);
        cmd.Parameters.AddWithValue("@id", m.Id);
        await cmd.ExecuteNonQueryAsync();
        if (m.Id == 0) m.Id = (int)cmd.LastInsertedId;
        return m.Id;
    }

    public async Task VerwijderMargeAsync(int id)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `KlantMarges` WHERE `KlantMargeID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ============================================================
    //  Prijsafspraken
    // ============================================================
    private const string AfspraakSelect =
        "SELECT p.`PrijsafspraakID`, p.`RelatieID`, p.`ArtikelID`, p.`Prijs`, p.`InkoopBijAfspraak`, p.`BerekendBijAfspraak`, " +
        "       p.`GeldigVan`, p.`GeldigTot`, p.`Opmerking`, COALESCE(p.`GewijzigdOp`, p.`AangemaaktOp`), " +
        "       COALESCE(a.`ArtikelCodeMDE`, ''), COALESCE(a.`OmschrijvingNL`, ''), COALESCE(a.`OmschrijvingEN`, ''), " +
        "       COALESCE(a.`VastgesteldeKostprijs`, 0), COALESCE(r.`name`, '') " +
        "  FROM `KlantPrijsafspraken` p " +
        "  LEFT JOIN `Artikelen` a ON a.`ArtikelID` = p.`ArtikelID` " +
        "  LEFT JOIN `Relations` r ON r.`id_supplier` = p.`RelatieID` ";

    private static Prijsafspraak LeesAfspraak(MySqlDataReader r) => new()
    {
        Id = r.GetInt32(0), KlantId = r.GetInt32(1), ArtikelId = r.GetInt32(2), Prijs = r.GetDecimal(3),
        InkoopBijAfspraak = r.GetDecimal(4), BerekendBijAfspraak = r.IsDBNull(5) ? null : r.GetDecimal(5),
        Van = LeesDat(r, 6), Tot = LeesDat(r, 7), Opmerking = r.GetString(8),
        Gewijzigd = r.IsDBNull(9) ? null : r.GetDateTime(9),
        Code = r.GetString(10), Omschrijving = r.GetString(11), OmschrijvingEn = r.GetString(12),
        KostNu = Math.Round(Convert.ToDecimal(r.GetValue(13)), 4), KlantNaam = r.GetString(14),
    };

    /// <summary>Alle afspraken van een klant (ook verlopen), op artikelcode.</summary>
    public async Task<List<Prijsafspraak>> AfsprakenVanKlantAsync(int klantId)
    {
        var lijst = new List<Prijsafspraak>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(AfspraakSelect + " WHERE p.`RelatieID` = @k ORDER BY a.`ArtikelCodeMDE`, p.`GeldigVan` DESC", cn);
        cmd.Parameters.AddWithValue("@k", klantId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(LeesAfspraak(r));
        return lijst;
    }

    /// <summary>Alle afspraken over een artikel (ook verlopen), op klantnaam.</summary>
    public async Task<List<Prijsafspraak>> AfsprakenVanArtikelAsync(int artikelId)
    {
        var lijst = new List<Prijsafspraak>();
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand(AfspraakSelect + " WHERE p.`ArtikelID` = @a ORDER BY r.`name`, p.`GeldigVan` DESC", cn);
        cmd.Parameters.AddWithValue("@a", artikelId);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) lijst.Add(LeesAfspraak(r));
        return lijst;
    }

    /// <summary>De afspraak die op deze dag geldt (bij overlap de laatst begonnen).</summary>
    public static Prijsafspraak? AfspraakOp(IEnumerable<Prijsafspraak> afspraken, DateOnly dag)
        => afspraken.Where(a => a.GeldigOp(dag)).OrderByDescending(a => a.Van ?? DateOnly.MinValue).ThenByDescending(a => a.Id).FirstOrDefault();

    /// <summary>
    /// Een afspraak bewaren. De inkoop wordt hier altijd opnieuw vastgelegd als de kostprijs van nu: wie de prijs
    /// vastlegt of wijzigt, doet dat met de inkoop van vandaag in gedachten.
    /// </summary>
    public async Task<int> BewaarAfspraakAsync(Prijsafspraak p, int? door, bool inkoopVastleggen = true)
    {
        await using var cn = await OpenAsync();
        if (inkoopVastleggen)
        {
            await using var k = new MySqlCommand("SELECT COALESCE(`VastgesteldeKostprijs`, 0) FROM `Artikelen` WHERE `ArtikelID` = @a", cn);
            k.Parameters.AddWithValue("@a", p.ArtikelId);
            var kost = await k.ExecuteScalarAsync();
            p.InkoopBijAfspraak = kost is null or DBNull ? 0 : Math.Round(Convert.ToDecimal(kost), 4);
            p.KostNu = p.InkoopBijAfspraak;
        }
        await using var cmd = new MySqlCommand(p.Id == 0
            ? "INSERT INTO `KlantPrijsafspraken` (`RelatieID`, `ArtikelID`, `Prijs`, `InkoopBijAfspraak`, `BerekendBijAfspraak`, " +
              "       `GeldigVan`, `GeldigTot`, `Opmerking`, `AangemaaktDoor`, `AangemaaktOp`) " +
              "VALUES (@k, @a, @p, @i, @b, @van, @tot, @o, @door, NOW())"
            : "UPDATE `KlantPrijsafspraken` SET `Prijs` = @p, `InkoopBijAfspraak` = @i, `BerekendBijAfspraak` = @b, `GeldigVan` = @van, " +
              "       `GeldigTot` = @tot, `Opmerking` = @o, `GewijzigdDoor` = @door, `GewijzigdOp` = NOW() " +
              " WHERE `PrijsafspraakID` = @id AND `RelatieID` = @k", cn);
        cmd.Parameters.AddWithValue("@k", p.KlantId);
        cmd.Parameters.AddWithValue("@a", p.ArtikelId);
        cmd.Parameters.AddWithValue("@p", Math.Round(p.Prijs, 4));
        cmd.Parameters.AddWithValue("@i", p.InkoopBijAfspraak);
        cmd.Parameters.AddWithValue("@b", p.BerekendBijAfspraak is decimal b ? Math.Round(b, 4) : DBNull.Value);
        cmd.Parameters.AddWithValue("@van", Dat(p.Van));
        cmd.Parameters.AddWithValue("@tot", Dat(p.Tot));
        cmd.Parameters.AddWithValue("@o", Kort(p.Opmerking, 200));
        cmd.Parameters.AddWithValue("@door", door is int d ? d : DBNull.Value);
        cmd.Parameters.AddWithValue("@id", p.Id);
        await cmd.ExecuteNonQueryAsync();
        if (p.Id == 0) p.Id = (int)cmd.LastInsertedId;
        p.Gewijzigd = DateTime.Now;
        return p.Id;
    }

    public async Task VerwijderAfspraakAsync(int id)
    {
        await using var cn = await OpenAsync();
        await using var cmd = new MySqlCommand("DELETE FROM `KlantPrijsafspraken` WHERE `PrijsafspraakID` = @id", cn);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ============================================================
    //  Prijs voor een klant
    // ============================================================

    /// <summary>Kostprijs × (1 + overhead) × (1 + marge), op centen. Zonder opbouw (oude instelling): kostprijs + toeslag.</summary>
    public static decimal Bereken(decimal kost, ToeslagOpbouw opbouw, decimal? klantMarge)
    {
        if (klantMarge is decimal m)
            return Math.Round(kost * (1 + (opbouw.Overhead ?? 0) / 100m) * (1 + m / 100m), 2);
        return opbouw.Verkoop(kost);
    }

    /// <summary>De prijs van het artikel voor deze klant op deze dag (standaard vandaag).</summary>
    public async Task<KlantPrijs> PrijsVoorKlantAsync(int artikelId, int klantId, DateOnly? dag = null)
    {
        var d = dag ?? Vandaag;
        await using var cn = await OpenAsync();
        var opbouw = await ToeslagOpbouw.LeesAsync(cn);
        decimal kost;
        await using (var k = new MySqlCommand("SELECT COALESCE(`VastgesteldeKostprijs`, 0) FROM `Artikelen` WHERE `ArtikelID` = @a", cn))
        {
            k.Parameters.AddWithValue("@a", artikelId);
            var v = await k.ExecuteScalarAsync();
            kost = v is null or DBNull ? 0 : Math.Round(Convert.ToDecimal(v), 4);
        }

        KlantMarge? marge = null;
        Prijsafspraak? afspraak = null;
        if (await TabellenAanwezigAsync())
        {
            marge = MargeOp(await MargesAsync(klantId), d);
            afspraak = AfspraakOp((await AfsprakenVanArtikelAsync(artikelId)).Where(a => a.KlantId == klantId), d);
        }

        var margePct = marge?.Marge ?? opbouw.Marge ?? 0;
        var berekend = Bereken(kost, opbouw, marge?.Marge);
        var bron = afspraak is not null ? KlantPrijsBron.Afspraak : marge is not null ? KlantPrijsBron.KlantMarge : KlantPrijsBron.Algemeen;
        return new KlantPrijs(afspraak?.Prijs ?? berekend, bron, afspraak, kost, berekend,
                              opbouw.Overhead, margePct, marge, opbouw);
    }

    /// <summary>
    /// De prijs voor de klant van een reeks artikelen in één keer (offertes, 9-12-2026): de opbouw, de marge van de klant
    /// en zijn afspraken één keer lezen, de kostprijzen in één vraag.
    /// </summary>
    public async Task<Dictionary<int, KlantPrijs>> PrijzenVoorKlantAsync(int klantId, IEnumerable<int> artikelIds, DateOnly? dag = null)
    {
        var d = dag ?? Vandaag;
        var ids = artikelIds.Distinct().ToList();
        var uit = new Dictionary<int, KlantPrijs>();
        if (ids.Count == 0) return uit;
        await using var cn = await OpenAsync();
        var opbouw = await ToeslagOpbouw.LeesAsync(cn);
        var kost = new Dictionary<int, decimal>();
        await using (var k = new MySqlCommand(
            $"SELECT `ArtikelID`, COALESCE(`VastgesteldeKostprijs`, 0) FROM `Artikelen` WHERE `ArtikelID` IN ({string.Join(",", ids)})", cn))
        await using (var r = await k.ExecuteReaderAsync())
            while (await r.ReadAsync()) kost[r.GetInt32(0)] = Math.Round(Convert.ToDecimal(r.GetValue(1)), 4);

        KlantMarge? marge = null;
        var afspraken = new List<Prijsafspraak>();
        if (await TabellenAanwezigAsync())
        {
            marge = MargeOp(await MargesAsync(klantId), d);
            afspraken = await AfsprakenVanKlantAsync(klantId);
        }
        var margePct = marge?.Marge ?? opbouw.Marge ?? 0;
        foreach (var id in ids)
        {
            var kp = kost.TryGetValue(id, out var kk) ? kk : 0;
            var afspraak = AfspraakOp(afspraken.Where(a => a.ArtikelId == id), d);
            var berekend = Bereken(kp, opbouw, marge?.Marge);
            var bron = afspraak is not null ? KlantPrijsBron.Afspraak : marge is not null ? KlantPrijsBron.KlantMarge : KlantPrijsBron.Algemeen;
            uit[id] = new KlantPrijs(afspraak?.Prijs ?? berekend, bron, afspraak, kp, berekend, opbouw.Overhead, margePct, marge, opbouw);
        }
        return uit;
    }

    /// <summary>
    /// Overhead en marge op materiaal voor een nieuwe calculatie van deze klant (9-12-2026): de overhead uit de algemene
    /// instellingen, de marge van de klant die vandaag geldt, anders de algemene marge. Null = niet ingesteld (dan blijft
    /// de calculatie op zijn eigen beginstand).
    /// </summary>
    public async Task<(decimal? Overhead, decimal? Marge, bool VanKlant)> MateriaalOpslagAsync(int? klantId)
    {
        await using var cn = await OpenAsync();
        var opbouw = await ToeslagOpbouw.LeesAsync(cn);
        KlantMarge? marge = null;
        if (klantId is int k && await TabellenAanwezigAsync()) marge = MargeOp(await MargesAsync(k), Vandaag);
        return (opbouw.Overhead, marge?.Marge ?? opbouw.Marge, marge is not null);
    }

    /// <summary>
    /// De opslag op de kostprijs voor deze klant als fractie (0,586 = 58,6 %): overhead en de marge van de klant
    /// gestapeld; zonder eigen marge de algemene toeslag. Voor de methode Standaard in offertes.
    /// </summary>
    public static decimal OpslagFractie(KlantPrijs kp)
        => kp.KlantMarge is { } m ? (1 + (kp.Overhead ?? 0) / 100m) * (1 + m.Marge / 100m) - 1 : kp.Opbouw.Totaal / 100m;

    /// <summary>
    /// Voorstel voor "geldig tot" van een nieuwe afspraak: het einde van de tariefafspraak van de klant die vandaag
    /// geldt, anders het einde van de klantmarge; anders leeg (onbeperkt).
    /// </summary>
    public async Task<DateOnly?> StandaardGeldigTotAsync(int klantId)
    {
        try
        {
            await using var cn = await OpenAsync();
            await using var cmd = new MySqlCommand(
                "SELECT `Geldigheid stop` FROM `Tariefafspraken` WHERE `Relation-id` = @k " +
                "   AND (`Geldigheid start` IS NULL OR `Geldigheid start` <= CURDATE()) " +
                "   AND `Geldigheid stop` >= CURDATE() ORDER BY `Geldigheid start` DESC LIMIT 1", cn);
            cmd.Parameters.AddWithValue("@k", klantId);
            var v = await cmd.ExecuteScalarAsync();
            if (v is not null and not DBNull) return DateOnly.FromDateTime(Convert.ToDateTime(v));
        }
        catch { /* geen tariefafspraken */ }
        try { return MargeOp(await MargesAsync(klantId), Vandaag)?.Tot; }
        catch { return null; }
    }
}
