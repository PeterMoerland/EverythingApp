using System.Globalization;
using System.Text;
using EverythingApp.Models;
using MySqlConnector;
using static System.Net.WebUtility;

namespace EverythingApp.Services;

/// <summary>
/// Het document met de prijsafspraken voor een klant (verzoek Peter, 9-12-2026), als PDF in dezelfde opmaak als de
/// factuur en de orderbevestiging: kop, logo en kleur van de gekozen BV, zelfde voet en Edge-afdruk (FactuurPdfService).
/// Alleen wat de klant mag zien: artikelcode, omschrijving, prijs en geldigheid; nooit inkoop of marge.
/// Nederlands of Engels (standaard Relations.FactuurEngels van de klant); Engels gebruikt OmschrijvingEN als die er is.
/// </summary>
public class PrijsafsprakenPdfService
{
    private readonly FactuurPdfService _factuur;
    private readonly IVerkoopOrderRepository _orders;
    private readonly Prijsafspraken _afspraken;
    private readonly string? _cs;

    public PrijsafsprakenPdfService(FactuurPdfService factuur, IVerkoopOrderRepository orders, Prijsafspraken afspraken, IConfiguration config)
    {
        _factuur = factuur;
        _orders = orders;
        _afspraken = afspraken;
        _cs = config.GetConnectionString("MDE");
    }

    /// <summary>Wat het venster als beginstand nodig heeft: taal van de klant en de BV die het vaakst aan hem factureerde.</summary>
    public async Task<(bool Engels, int? BvId)> StandaardAsync(int klantId)
    {
        bool engels = false;
        int? bv = null;
        try
        {
            await using var cn = new MySqlConnection(_cs);
            await cn.OpenAsync();
            await using (var t = new MySqlCommand("SELECT COALESCE(`FactuurEngels`, 0) FROM `Relations` WHERE `id_supplier` = @k", cn))
            {
                t.Parameters.AddWithValue("@k", klantId);
                engels = Convert.ToInt32(await t.ExecuteScalarAsync() ?? 0) != 0;
            }
            await using (var b = new MySqlCommand(
                "SELECT `Werkmaatschappij` FROM `Invoices` WHERE `Customer-id` = @k AND `Werkmaatschappij` IS NOT NULL " +
                " GROUP BY `Werkmaatschappij` ORDER BY COUNT(*) DESC LIMIT 1", cn))
            {
                b.Parameters.AddWithValue("@k", klantId);
                var v = await b.ExecuteScalarAsync();
                if (v is not null and not DBNull) bv = Convert.ToInt32(v);
            }
        }
        catch { /* beginstand is een gemak; zonder gaat het ook */ }
        return (engels, bv);
    }

    public static string Bestandsnaam(string klant, bool engels, DateOnly datum)
    {
        var naam = string.Concat((klant.Length > 0 ? klant : "klant").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)).Trim();
        return $"{(engels ? "Price agreements" : "Prijsafspraken")} {naam} {datum:yyyy-MM-dd}.pdf";
    }

    /// <summary>De afspraken die op <paramref name="datum"/> gelden of daarna ingaan, op artikelcode (per artikel de geldende).</summary>
    public async Task<List<Prijsafspraak>> RegelsAsync(int klantId, DateOnly datum)
    {
        var alle = await _afspraken.AfsprakenVanKlantAsync(klantId);
        return alle.Where(a => a.Tot is null || a.Tot >= datum)
                   .GroupBy(a => a.ArtikelId)
                   .Select(g => Prijsafspraken.AfspraakOp(g, datum) ?? g.OrderBy(a => a.Van ?? DateOnly.MinValue).First())
                   .OrderBy(a => a.Code, StringComparer.OrdinalIgnoreCase)
                   .ToList();
    }

    public async Task<(byte[] Pdf, int Regels)> MaakAsync(int klantId, int bvId, bool engels, string tav, DateOnly datum, CancellationToken stop = default)
    {
        var afzender = await _orders.AfzenderAsync(bvId);
        _factuur.VulAfzender(afzender);
        var klant = await _orders.KlantAdresAsync(klantId);
        klant.Tav = tav.Trim();
        var regels = await RegelsAsync(klantId, datum);
        return (await _factuur.NaarPdfAsync(Html(klant, afzender, regels, engels, datum), stop), regels.Count);
    }

    public string Html(FactuurAdres k, FactuurAfzender a, List<Prijsafspraak> regels, bool en, DateOnly datum)
    {
        string T(string nl, string eng) => en ? eng : nl;
        var cultuur = new CultureInfo(en ? "en-IE" : "nl-NL");
        string Geld(decimal w) => w.ToString("C2", cultuur);
        string Dat(DateOnly d) => d.ToString("dd-MM-yyyy");

        var titel = T("Prijsafspraken", "Price agreements");
        var sb = new StringBuilder();
        FactuurPdfService.Begin(sb, a, $"{titel} {k.Naam}", liggend: false, Voet(a, T("Btw", "VAT")));

        // ---- kop: logo en afzender ----
        sb.Append("<header class='kop'>");
        sb.Append(a.LogoDataUri.Length > 0 ? $"<img class='logo' src='{a.LogoDataUri}' alt=''>" : $"<div class='logo-tekst'>{H(a.Naam)}</div>");
        sb.Append("<div class='afzender'>");
        sb.Append($"<div class='afz-naam'>{H(a.Naam)}</div>");
        sb.Append($"<div>{H(a.Adres)}</div><div>{H(FactuurPdfService.Plaats(a.Postcode, a.Plaats))}</div>");
        foreach (var r in a.Regels) sb.Append($"<div>{H(r)}</div>");
        if (a.Email.Length > 0 && !a.Regels.Any(r => r.Contains('@'))) sb.Append($"<div>{H(a.Email)}</div>");
        sb.Append("</div></header>");

        // ---- adres en gegevens ----
        sb.Append("<section class='adresrij'><div class='adres'>");
        sb.Append($"<div class='klantnaam'>{H(k.Naam)}</div>");
        if (k.Tav.Length > 0) sb.Append($"<div>{T("t.a.v.", "Attn.")} {H(k.Tav)}</div>");
        sb.Append($"<div>{H(k.Adres)}</div><div>{H(FactuurPdfService.Plaats(k.Postcode, k.Plaats.ToUpperInvariant()))}</div>");
        if (k.Landnummer != 31 && k.Land.Length > 0) sb.Append($"<div>{H(k.Land.ToUpperInvariant())}</div>");
        sb.Append("</div><table class='meta'>");
        FactuurPdfService.Meta(sb, T("Datum", "Date"), Dat(DateOnly.FromDateTime(DateTime.Today)), vet: true);
        if (datum != DateOnly.FromDateTime(DateTime.Today)) FactuurPdfService.Meta(sb, T("Geldend op", "Valid on"), Dat(datum));
        FactuurPdfService.Meta(sb, T("Aantal artikelen", "Number of items"), regels.Count.ToString(cultuur));
        sb.Append("</table></section>");

        sb.Append($"<div class='titelrij'><h1>{H(titel)}</h1></div>");
        sb.Append($"<div class='onderwerp'>{T("Overzicht van de prijzen die wij met u hebben afgesproken.", "Overview of the prices we have agreed with you.")}</div>");

        // ---- regels ----
        if (regels.Count == 0)
        {
            sb.Append($"<div class='betalen'>{T("Er zijn op dit moment geen lopende prijsafspraken.", "There are currently no price agreements in force.")}</div>");
        }
        else
        {
            sb.Append("<table class='regels'><thead><tr>");
            sb.Append($"<th>{T("Artikelcode", "Item code")}</th><th>{T("Omschrijving", "Description")}</th>");
            sb.Append($"<th class='r'>{T("Prijs per stuk", "Unit price")}</th><th class='r'>{T("Geldig vanaf", "Valid from")}</th><th class='r'>{T("Geldig tot en met", "Valid until")}</th></tr></thead><tbody>");
            foreach (var r in regels)
            {
                var oms = en && r.OmschrijvingEn.Trim().Length > 0 ? r.OmschrijvingEn : r.Omschrijving;
                var regel = H(oms);
                if (r.Opmerking.Length > 0) regel += $"<div class='klein'>{H(r.Opmerking)}</div>";
                sb.Append($"<tr><td class='nb'>{H(r.Code.Length > 0 ? r.Code : "#" + r.ArtikelId)}</td><td>{regel}</td>" +
                          $"<td class='r'>{Geld(r.Prijs)}</td><td class='r'>{(r.Van is DateOnly v ? Dat(v) : "")}</td>" +
                          $"<td class='r'>{(r.Tot is DateOnly t ? Dat(t) : T("tot wederopzegging", "until further notice"))}</td></tr>");
            }
            sb.Append("</tbody></table>");
        }

        sb.Append("<div class='betalen'>" + T(
            "Alle prijzen zijn in euro's, exclusief btw en exclusief verzendkosten, en gelden per stuk tenzij anders vermeld. " +
            "De afspraken gelden binnen de genoemde periode; bij een wezenlijke stijging van onze inkoopprijzen nemen wij vooraf contact met u op. " +
            "Op al onze aanbiedingen en leveringen zijn onze algemene voorwaarden van toepassing.",
            "All prices are in euros, excluding VAT and shipping costs, and apply per piece unless stated otherwise. " +
            "The agreements apply within the stated period; in case of a substantial increase in our purchase prices we will contact you in advance. " +
            "Our general terms and conditions apply to all our offers and deliveries.") + "</div>");

        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static string Voet(FactuurAfzender a, string btw)
    {
        var delen = new List<string> { a.Naam };
        if (a.Kvk.Length > 0) delen.Add($"KvK {a.Kvk}");
        if (a.Btw.Length > 0) delen.Add($"{btw} {a.Btw}");
        return string.Join("  ·  ", delen);
    }

    private static string H(string? tekst) => HtmlEncode(tekst ?? "");
}
