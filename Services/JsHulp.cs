using Microsoft.JSInterop;

namespace EverythingApp.Services;

/// <summary>
/// JavaScript aanroepen zonder op de uitkomst te wachten (bij het opruimen van een pagina, of een melding die niet hoeft
/// te slagen). Met <c>_ = JS.InvokeVoidAsync(...)</c> belandt een mislukte aanroep als "Fout in een achtergrondtaak" in
/// logboek\fouten.txt: na het voorladen (statisch gerenderd, er is nog geen browser) of als de verbinding al weg is,
/// kan JavaScript niet. Hier wordt die fout opgevangen en genegeerd (fouten.txt 9-12-2026).
/// </summary>
public static class JsHulp
{
    /// <summary>Roep <paramref name="functie"/> aan in de browser als dat kan; lukt het niet, dan gebeurt er niets.</summary>
    public static void Probeer(this IJSRuntime js, string functie, params object?[] args)
    {
        try { _ = Stil(js.InvokeVoidAsync(functie, args)); }
        catch { /* geen browser (voorladen) of de verbinding is weg */ }
    }

    private static async Task Stil(ValueTask taak)
    {
        try { await taak; }
        catch { /* idem; zo blijft de fout niet onopgemerkt in een taak hangen */ }
    }
}
