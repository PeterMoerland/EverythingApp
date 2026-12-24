using MySqlConnector;

namespace EverythingApp.Services;

/// <summary>Wat een import gedaan heeft.</summary>
public record InvImpUitkomst(int Samenstellingen, int Nieuw, int Weg, int Aantal, int Vinkjes);

/// <summary>
/// De artikeldatabase bijwerken met een export uit Inventor (wens gebruiker 30-11-2026): de directe onderdelen van
/// elke samenstelling in de boom in ArtikelSamenstelling zetten en het vinkje Samenstelling op het artikel aanzetten.
/// Het rekenwerk staat in <see cref="InventorSamenstellingPlan"/>.
///
/// De bron staat per regel: InventorImport = 1 (bestond al, uit Access) en, na het script
/// ArtikelSamenstelling_InventorBron_MariaDB.sql, InventorAssemblyExportID, ImportOp en ImportDoor. Zonder die
/// kolommen wordt er niets geschreven. Handmatige regels (InventorImport leeg of 0) worden nooit aangeraakt.
/// </summary>
public class InventorSamenstellingen
{
    private readonly string? _cs;
    private readonly InventorBoom _boom;

    public InventorSamenstellingen(IConfiguration config, InventorBoom boom)
    {
        _cs = config.GetConnectionString("MDE");
        _boom = boom;
    }

    private bool _kolommen;

    /// <summary>Staan de bronkolommen in ArtikelSamenstelling (het script van 30-11-2026)?</summary>
    public async Task<bool> KolommenAanwezigAsync()
    {
        if (_kolommen || !_boom.Beschikbaar) return _kolommen;
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var cmd = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'ArtikelSamenstelling' " +
            "   AND COLUMN_NAME IN ('InventorAssemblyExportID', 'ImportOp', 'ImportDoor')", cn);
        return _kolommen = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 3;      // "nee" niet onthouden: het script kan nog gedraaid worden
    }

    /// <summary>Het overzicht van wat een import zou doen; er wordt niets geschreven.
    /// <paramref name="alsHoofd"/> (wens Peter 11-12-2026): de onderdelen van de export komen onder dít artikel in plaats
    /// van onder het hoofdartikel van de export; dat hoofdartikel zelf wordt dan overgeslagen.</summary>
    public async Task<InvImpPlan> PlanAsync(int exportId, bool overslaan, int? alsHoofd = null)
    {
        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        return await PlanAsync(cn, null, exportId, overslaan, alsHoofd);
    }

    private async Task<InvImpPlan> PlanAsync(MySqlConnection cn, MySqlTransaction? tx, int exportId, bool overslaan, int? alsHoofd = null)
    {
        var regels = await _boom.RegelsAsync(exportId);
        if (regels.Count == 0) throw new InvalidOperationException($"Export {exportId} heeft geen regels (meer).");

        // een artikel dat intussen verwijderd is telt als "geen artikel"
        var ids = regels.Where(r => r.ArtikelId is not null).Select(r => r.ArtikelId!.Value).Distinct().ToList();
        // een ander hoofdartikel: de bovenste regel van de boom (zonder regel erboven) telt als dat artikel
        var hoofdNaam = "";
        if (alsHoofd is int h)
        {
            if (regels.Any(r => !IsHoofd(r, regels) && r.ArtikelId == h))
                throw new InvalidOperationException($"Artikel {h} zit zelf als onderdeel in deze export; dan kan de export er niet onder.");
            await using var cmd = new MySqlCommand("SELECT TRIM(CONCAT_WS(' ', `ArtikelCodeMDE`, `OmschrijvingNL`)) FROM `Artikelen` WHERE `ArtikelID` = @id", cn, tx);
            cmd.Parameters.AddWithValue("@id", h);
            hoofdNaam = await cmd.ExecuteScalarAsync() as string ?? throw new InvalidOperationException($"Artikel {h} bestaat niet (meer).");
            if (hoofdNaam.Length == 0) hoofdNaam = "artikel " + h;
            if (!ids.Contains(h)) ids.Add(h);
        }
        var bestaat = new HashSet<int>();
        if (ids.Count > 0)
        {
            await using var cmd = new MySqlCommand($"SELECT `ArtikelID` FROM `Artikelen` WHERE `ArtikelID` IN ({string.Join(",", ids)})", cn, tx);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) bestaat.Add(r.GetInt32(0));
        }

        var invoer = regels.Select(r => alsHoofd is int doel && IsHoofd(r, regels)
            ? new InvImpInvoer(r.Volgnummer, r.Ouder, r.Aantal, doel, hoofdNaam, false)
            : new InvImpInvoer(r.Volgnummer, r.Ouder, r.Aantal,
                               r.ArtikelId is int a && bestaat.Contains(a) ? a : null, Naam(r), r.Dummy)).ToList();

        // wat er nu onder de samenstellingen van deze export staat
        var nummers = invoer.Select(r => r.Volgnummer).ToHashSet();
        var metKinderen = invoer.Where(r => r.Ouder is int o && nummers.Contains(o)).Select(r => r.Ouder!.Value).ToHashSet();
        var ouders = invoer.Where(r => metKinderen.Contains(r.Volgnummer) && r.ArtikelId is not null).Select(r => r.ArtikelId!.Value).Distinct().ToList();
        var bestaand = new List<InvImpBestaand>();
        if (ouders.Count > 0)
        {
            await using var cmd = new MySqlCommand(
                "SELECT s.`ArtikelSamenstellingID`, s.`ArtikelParentID`, s.`ArtikelID`, COALESCE(s.`Aantal`, 0), COALESCE(s.`InventorImport`, 0), " +
                "       TRIM(CONCAT_WS(' ', a.`ArtikelCodeMDE`, a.`OmschrijvingNL`)) " +
                "  FROM `ArtikelSamenstelling` s LEFT JOIN `Artikelen` a ON a.`ArtikelID` = s.`ArtikelID` " +
                $" WHERE s.`ArtikelParentID` IN ({string.Join(",", ouders)})" + (tx is null ? "" : " FOR UPDATE"), cn, tx);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var id = Convert.ToInt32(r.GetValue(2));
                var naam = r.IsDBNull(5) ? "" : r.GetString(5);
                bestaand.Add(new InvImpBestaand(r.GetInt32(0), Convert.ToInt32(r.GetValue(1)), id, Convert.ToDouble(r.GetValue(3)),
                                              Convert.ToInt64(r.GetValue(4)) != 0, naam.Length > 0 ? naam : "artikel " + id));
            }
        }
        return InventorSamenstellingPlan.Maak(invoer, bestaand, overslaan);
    }

    /// <summary>De bovenste regel van de boom: de samenstelling van de export zelf (geen regel erboven).</summary>
    private static bool IsHoofd(InventorRegel r, IReadOnlyList<InventorRegel> regels)
        => r.Ouder is not int o || o == r.Volgnummer || !regels.Any(x => x.Volgnummer == o);

    /// <summary>De naam van een regel in het overzicht: de artikelcode met omschrijving, anders de naam uit Inventor.</summary>
    private static string Naam(InventorRegel r)
    {
        var artikel = $"{r.ArtikelCode} {r.ArtikelOmschrijving}".Trim();
        if (artikel.Length > 0) return artikel;
        var inventor = $"{r.Partnummer} {r.Omschrijving}".Trim();
        return inventor.Length > 0 ? inventor : r.ArtikelId is int a ? "artikel " + a : "(zonder naam)";
    }

    /// <summary>
    /// De import uitvoeren: het plan opnieuw maken binnen de transactie (met de regels op slot) en toepassen. Mislukt er
    /// iets, dan verandert er niets. Een fout als de import wordt tegengehouden door regels zonder artikel.
    /// </summary>
    public async Task<InvImpUitkomst> VoerUitAsync(int exportId, bool overslaan, int? door, int? alsHoofd = null)
    {
        if (!_boom.Beschikbaar) throw new InvalidOperationException("Er is geen database.");
        if (!await KolommenAanwezigAsync())
            throw new InvalidOperationException("De bronkolommen ontbreken nog: draai eerst ArtikelSamenstelling_InventorBron_MariaDB.sql.");

        await using var cn = new MySqlConnection(_cs);
        await cn.OpenAsync();
        await using var tx = await cn.BeginTransactionAsync();
        var plan = await PlanAsync(cn, tx, exportId, overslaan, alsHoofd);
        if (plan.Geblokkeerd) throw new InvalidOperationException($"{plan.Zonder.Count} regels hebben geen artikel; koppel ze eerst of sla ze over.");

        int nieuw = 0, weg = 0, anders = 0, vinkjes = 0;
        foreach (var s in plan.Samenstellingen)
        {
            foreach (var r in s.Regels)
            {
                switch (r.Soort)
                {
                    case InvImpSoort.Nieuw:
                    {
                        await using var cmd = new MySqlCommand(
                            "INSERT INTO `ArtikelSamenstelling` (`ArtikelParentID`, `ArtikelID`, `Aantal`, `InventorImport`, `InventorAssemblyExportID`, `ImportOp`, `ImportDoor`) " +
                            "VALUES (@p, @a, @n, 1, @e, NOW(), @d)", cn, tx);
                        cmd.Parameters.AddWithValue("@p", s.ArtikelId);
                        cmd.Parameters.AddWithValue("@a", r.ArtikelId);
                        cmd.Parameters.AddWithValue("@n", r.Aantal);
                        cmd.Parameters.AddWithValue("@e", exportId);
                        cmd.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                        await cmd.ExecuteNonQueryAsync();
                        nieuw++;
                        break;
                    }
                    case InvImpSoort.Aantal:
                    {
                        await using var cmd = new MySqlCommand(
                            "UPDATE `ArtikelSamenstelling` SET `Aantal` = @n WHERE `ArtikelSamenstellingID` = @id AND COALESCE(`InventorImport`, 0) <> 0", cn, tx);
                        cmd.Parameters.AddWithValue("@n", r.Aantal);
                        cmd.Parameters.AddWithValue("@id", r.RegelId);
                        await cmd.ExecuteNonQueryAsync();
                        anders++;
                        break;
                    }
                    case InvImpSoort.Weg:
                    {
                        // alleen een regel uit Inventor: een handmatige regel gaat hier nooit mee weg
                        await using var cmd = new MySqlCommand(
                            "DELETE FROM `ArtikelSamenstelling` WHERE `ArtikelSamenstellingID` = @id AND COALESCE(`InventorImport`, 0) <> 0", cn, tx);
                        cmd.Parameters.AddWithValue("@id", r.RegelId);
                        await cmd.ExecuteNonQueryAsync();
                        weg++;
                        break;
                    }
                }
            }

            // de bron bijwerken op alle Inventor-regels van deze samenstelling, ook de ongewijzigde: zo is te zien met welke
            // export ze voor het laatst vergeleken zijn
            await using (var bron = new MySqlCommand(
                "UPDATE `ArtikelSamenstelling` SET `InventorAssemblyExportID` = @e, `ImportOp` = NOW(), `ImportDoor` = @d " +
                " WHERE `ArtikelParentID` = @p AND COALESCE(`InventorImport`, 0) <> 0", cn, tx))
            {
                bron.Parameters.AddWithValue("@e", exportId);
                bron.Parameters.AddWithValue("@d", (object?)door ?? DBNull.Value);
                bron.Parameters.AddWithValue("@p", s.ArtikelId);
                await bron.ExecuteNonQueryAsync();
            }

            // het vinkje Samenstelling op het artikel, als er onderdelen onder staan
            if (s.Regels.Any(r => r.Soort != InvImpSoort.Weg))
            {
                await using var vink = new MySqlCommand(
                    "UPDATE `Artikelen` SET `Samenstelling` = 1 WHERE `ArtikelID` = @p AND COALESCE(`Samenstelling`, 0) = 0", cn, tx);
                vink.Parameters.AddWithValue("@p", s.ArtikelId);
                vinkjes += await vink.ExecuteNonQueryAsync();
            }
        }
        // Content Center (24-12-2026): per samenstelling en onderdeel wat de export zegt, op alle Inventor-regels van de
        // samenstellingen in het plan (ook de ongewijzigde). Onbekend in de export = de regel blijft zoals hij was.
        if (await SamenstellingKolommen.ContentCenterAsync(cn, tx))
        {
            var regels = await _boom.RegelsAsync(exportId);
            var opNummer = regels.GroupBy(r => r.Volgnummer).ToDictionary(g => g.Key, g => g.First());
            var inPlan = plan.Samenstellingen.Select(s => s.ArtikelId).ToHashSet();
            var cc = new Dictionary<(int Ouder, int Kind), bool>();
            foreach (var r in regels)
            {
                if (r.Dummy || r.ContentCenter is not bool is_cc || r.ArtikelId is not int kind) continue;
                if (r.Ouder is not int o || o == r.Volgnummer || !opNummer.TryGetValue(o, out var boven)) continue;
                var ouder = alsHoofd is int doel && IsHoofd(boven, regels) ? doel : boven.ArtikelId;
                if (ouder is not int ouderId || !inPlan.Contains(ouderId)) continue;
                // twee parts die hetzelfde artikel zijn: alleen Content Center als ze het allebei zijn
                cc[(ouderId, kind)] = cc.TryGetValue((ouderId, kind), out var al) ? al && is_cc : is_cc;
            }
            foreach (var ((ouderId, kind), waarde) in cc)
            {
                await using var zet = new MySqlCommand(
                    "UPDATE `ArtikelSamenstelling` SET `ContentCenter` = @c " +
                    " WHERE `ArtikelParentID` = @p AND `ArtikelID` = @a AND COALESCE(`InventorImport`, 0) <> 0", cn, tx);
                zet.Parameters.AddWithValue("@c", waarde ? 1 : 0);
                zet.Parameters.AddWithValue("@p", ouderId);
                zet.Parameters.AddWithValue("@a", kind);
                await zet.ExecuteNonQueryAsync();
            }
        }
        await tx.CommitAsync();
        return new InvImpUitkomst(plan.Samenstellingen.Count, nieuw, weg, anders, vinkjes);
    }
}
