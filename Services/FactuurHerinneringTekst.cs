using System.Globalization;
using EverythingApp.Models;

namespace EverythingApp.Services;

/// <summary>
/// De tekst van de mail bij een eerste of tweede betalingsherinnering (verzoek Edwin 7-12-2026). Een gewone factuur, een
/// derde herinnering, een creditfactuur en een proforma houden de standaardtekst uit General_settings (eInvoiceMailTekst).
/// De teksten zijn sjablonen met invulvelden ({fn}, {bedrag}, …). Ze zijn aan te passen in Beheer ▸ Instellingen ▸ Facturen
/// (kolommen uit Factuur_Herinneringsteksten_MariaDB.sql); is daar niets ingevuld, dan gelden de teksten hieronder.
/// De ingevulde tekst staat in het venster Factuur versturen en is daar nog aan te passen voor het versturen.
/// </summary>
public static class FactuurHerinneringTekst
{
    private static readonly CultureInfo Nl = CultureInfo.GetCultureInfo("nl-NL");

    /// <summary>De kolommen in General_settings, met hun naam op de pagina Instellingen.</summary>
    public static readonly (string Kolom, string Label, int Herinnering, bool Engels)[] Velden =
    {
        ("eInvoiceHerinnering1_NL", "1e herinnering Nederlands", 1, false),
        ("eInvoiceHerinnering1_EN", "1e herinnering Engels", 1, true),
        ("eInvoiceHerinnering2_NL", "2e herinnering Nederlands", 2, false),
        ("eInvoiceHerinnering2_EN", "2e herinnering Engels", 2, true),
    };

    /// <summary>De invulvelden, met uitleg voor de pagina Instellingen.</summary>
    public static readonly (string Veld, string Uitleg)[] Invulvelden =
    {
        ("{fn}", "factuurnummer"),
        ("{factuurdatum}", "datum van de factuur"),
        ("{bedrag}", "bedrag inclusief btw, bv. € 1.210,00"),
        ("{contact}", "contactpersoon voor facturen van de klant, anders heer/mevrouw"),
        ("{herinnering1}", "datum waarop de eerste herinnering verstuurd is"),
        ("{uiterlijk}", "vandaag plus 7 dagen"),
        ("{iban}", "rekeningnummer van de BV die factureert"),
        ("{bedrijf}", "naam van de BV die factureert"),
        ("{naam}", "naam van wie de mail verstuurt"),
    };

    /// <summary>De kolom voor deze herinnering en taal, of null als er geen eigen tekst voor is.</summary>
    public static string? Kolom(int herinnering, bool engels)
        => Velden.Where(v => v.Herinnering == herinnering && v.Engels == engels).Select(v => v.Kolom).FirstOrDefault();

    /// <summary>De tekst die geldt zolang er in Instellingen niets is ingevuld.</summary>
    public static string Standaard(string kolom) => kolom switch
    {
        "eInvoiceHerinnering1_NL" => "Beste heer/mevrouw,\n\nGraag uw aandacht voor onze betalingsherinnering in de bijlage.",
        "eInvoiceHerinnering1_EN" => "Dear sir/madam,\n\nWe would like to draw your attention to our payment reminder in the attachment.",
        "eInvoiceHerinnering2_NL" =>
            "Beste {contact},\n\n" +
            "Op {herinnering1} hebben wij u reeds een betalingsherinnering gestuurd voor factuur {fn} van {factuurdatum} ter grootte van {bedrag}.\n\n" +
            "Tot op heden hebben wij de betaling nog niet ontvangen. Het openstaande bedrag bedraagt nog steeds {bedrag}.\n\n" +
            "Wij verzoeken u vriendelijk doch dringend het openstaande bedrag binnen 7 dagen na heden (uiterlijk {uiterlijk}) over te maken op rekeningnummer:\n\n" +
            "{iban}\nt.n.v. {bedrijf}\no.v.v. factuur {fn}\n\n" +
            "Mocht de betaling in de tussentijd al zijn verricht, dan kunt u deze e-mail als niet verzonden beschouwen.\n\n" +
            "Indien u vragen heeft over de factuur of de betaling, neem dan gerust contact met ons op.\n\n" +
            "Bij uitblijven van betaling binnen de gestelde termijn zijn wij genoodzaakt het openstaande bedrag uit handen te geven aan een incassobureau. De hieruit voortvloeiende kosten komen voor uw rekening.\n\n" +
            "Wij rekenen op een spoedige betaling.\n\n" +
            "Met vriendelijke groet,\n\n{naam}\n{bedrijf}",
        "eInvoiceHerinnering2_EN" =>
            "Dear {contact},\n\n" +
            "On {herinnering1} we sent you a payment reminder for invoice {fn} dated {factuurdatum} for the amount of {bedrag}.\n\n" +
            "To date we have not received your payment. The outstanding amount is still {bedrag}.\n\n" +
            "We kindly but urgently request you to transfer the outstanding amount within 7 days from today (no later than {uiterlijk}) to account number:\n\n" +
            "{iban}\nin the name of {bedrijf}\nquoting invoice {fn}\n\n" +
            "If you have made the payment in the meantime, please disregard this e-mail.\n\n" +
            "If you have any questions about the invoice or the payment, please feel free to contact us.\n\n" +
            "If payment is not received within the stated period, we will be forced to hand over the outstanding amount to a debt collection agency. The resulting costs will be for your account.\n\n" +
            "We count on your prompt payment.\n\n" +
            "Kind regards,\n\n{naam}\n{bedrijf}",
        _ => "",
    };

    /// <summary>De ingevulde tekst, of null als voor deze factuur de gewone factuurtekst geldt.</summary>
    /// <param name="instellingen">De regel uit General_settings (op kolomnaam); mag leeg zijn of de kolommen missen.</param>
    /// <param name="eersteHerinnering">Wanneer de eerste herinnering verstuurd is; null = niet bekend.</param>
    /// <param name="afzenderNaam">Wie de mail verstuurt.</param>
    public static string? Maak(FactuurPdfGegevens g, IReadOnlyDictionary<string, object?>? instellingen, DateTime? eersteHerinnering,
                               string afzenderNaam, DateTime vandaag)
    {
        var f = g.Factuur;
        if (f.BedragExBtw < 0 || Kolom(f.Herinnering, f.Engels) is not { } kolom) return null;
        var sjabloon = instellingen is not null && instellingen.TryGetValue(kolom, out var w) && w?.ToString() is { } eigen && eigen.Trim().Length > 0
            ? eigen : Standaard(kolom);
        return Vul(sjabloon, g, eersteHerinnering, afzenderNaam, vandaag);
    }

    /// <summary>Vult de invulvelden in een sjabloon in.</summary>
    public static string Vul(string sjabloon, FactuurPdfGegevens g, DateTime? eersteHerinnering, string afzenderNaam, DateTime vandaag)
    {
        var f = g.Factuur;
        var en = f.Engels;
        // De contactpersoon voor facturen van de klant; staat daar een afdeling ("Administratie", "Crediteuren Administratie"),
        // dan de algemene aanhef.
        var contact = g.Klant.Tav.Trim();
        if (contact.Length == 0 || new[] { "administrat", "crediteur", "debiteur", "boekhoud", "afd", "account", "financ", "invoice", "factu" }
                .Any(w => contact.Contains(w, StringComparison.OrdinalIgnoreCase))) contact = en ? "sir/madam" : "heer/mevrouw";

        var tekst = sjabloon.Replace("\r\n", "\n");
        // De datum van de eerste herinnering is niet altijd terug te vinden: dan "Eerder hebben wij…" in plaats van "Op … hebben wij…".
        if (eersteHerinnering is null)
            tekst = tekst.Replace("Op {herinnering1}", "Eerder").Replace("On {herinnering1}", "Earlier")
                         .Replace("{herinnering1}", en ? "an earlier date" : "een eerdere datum");
        // Zonder factuurdatum ook het woord ervoor weg.
        if (f.Factuurdatum is null)
            tekst = tekst.Replace(" van {factuurdatum}", "").Replace(" dated {factuurdatum}", "").Replace("{factuurdatum}", "");

        return tekst
            .Replace("{fn}", f.Factuurnummer)
            .Replace("{factuurdatum}", f.Factuurdatum?.ToString("dd-MM-yyyy") ?? "")
            .Replace("{bedrag}", "€ " + f.BedragInclBtw.ToString("N2", Nl))
            .Replace("{contact}", contact)
            .Replace("{herinnering1}", eersteHerinnering?.ToString("dd-MM-yyyy") ?? "")
            .Replace("{uiterlijk}", vandaag.AddDays(7).ToString("dd-MM-yyyy"))
            .Replace("{iban}", FactuurPdfService.IbanLeesbaar(g.Afzender.Iban))
            .Replace("{bedrijf}", g.Afzender.Naam.Trim())
            .Replace("{naam}", afzenderNaam.Trim());
    }
}
