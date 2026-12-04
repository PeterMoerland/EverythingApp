using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace EverythingApp.Services;

/// <summary>
/// Maakt een labelbestand (.lblx) voor NiceLabel, het pakket bij de Altec-labelprinter (Tools ▸ Labels, wens Peter
/// 4-12-2026). Een .lblx is een zip met het ontwerp als XML (Formats/&lt;naam&gt;) en een omslagbestandje (.slnx).
/// Er wordt niets zelf opgebouwd: het voorbeeld van MDE (Templates/Labels/pcb-15x8-3-op-rij.lblx, labels van 15 × 8 mm,
/// drie op een rij, printer Altec TTP-343 Plus) is het sjabloon. Daarin staat per label een eigen ontwerp
/// (DocumentDesign) met twee tekstregels; het eerste ontwerp is het voorbeeld dat per label gekopieerd wordt, met de
/// nieuwe teksten en nieuwe Id's. De rest van het bestand (rol, printer, namen) blijft zoals het was, zodat NiceLabel
/// het bestand zo dicht mogelijk bij zijn eigen bestanden vindt.
/// </summary>
public static class LabelMaker
{
    public const int MaxLabels = 300;
    private const string Sjabloon = "EverythingApp.Templates.Labels.pcb-15x8-3-op-rij.lblx";

    /// <summary>Eén label: de bovenste en de onderste regel.</summary>
    public record Label(string Regel1, string Regel2);

    /// <summary>De labels voor een reeks serienummers van één artikel: "P/N 56109" en "S/N 106", "S/N 107", …</summary>
    public static List<Label> PcbLabels(string partnummer, long startSerie, int aantal)
    {
        var lijst = new List<Label>();
        for (var i = 0; i < aantal; i++) lijst.Add(new Label("P/N " + partnummer.Trim(), "S/N " + (startSerie + i)));
        return lijst;
    }

    /// <summary>Het .lblx-bestand met deze labels. Gooit een <see cref="InvalidOperationException"/> met een leesbare tekst.</summary>
    public static byte[] MaakLblx(IReadOnlyList<Label> labels)
    {
        if (labels.Count == 0) throw new InvalidOperationException("Er zijn geen labels om te maken.");
        if (labels.Count > MaxLabels) throw new InvalidOperationException($"Hooguit {MaxLabels} labels per bestand.");

        using var bron = typeof(LabelMaker).Assembly.GetManifestResourceStream(Sjabloon)
            ?? throw new InvalidOperationException("Het sjabloon voor de labels ontbreekt in de app.");
        using var zipIn = new ZipArchive(bron, ZipArchiveMode.Read);
        using var uit = new MemoryStream();
        using (var zipUit = new ZipArchive(uit, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var deel in zipIn.Entries)
            {
                byte[] inhoud;
                using (var s = deel.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); inhoud = m.ToArray(); }
                if (deel.FullName.StartsWith("Formats/", StringComparison.OrdinalIgnoreCase)) inhoud = VulOntwerp(inhoud, labels);
                var nieuw = zipUit.CreateEntry(deel.FullName, CompressionLevel.Optimal);
                using var doel = nieuw.Open();
                doel.Write(inhoud);
            }
        }
        return uit.ToArray();
    }

    /// <summary>Het ontwerp-XML met voor elk label een kopie van het eerste ontwerp uit het sjabloon.</summary>
    private static byte[] VulOntwerp(byte[] xml, IReadOnlyList<Label> labels)
    {
        // het sjabloon heeft een BOM en CRLF; zo schrijven we het ook weer weg
        var doc = XDocument.Parse(new UTF8Encoding(false).GetString(xml).TrimStart('﻿'), LoadOptions.None);
        var ontwerpen = doc.Root?.Element("DocumentDesigns") ?? throw new InvalidOperationException("Het sjabloon voor de labels is niet te lezen (geen ontwerpen).");
        var voorbeeld = ontwerpen.Elements().FirstOrDefault() ?? throw new InvalidOperationException("Het sjabloon voor de labels is niet te lezen (geen voorbeeldlabel).");
        var teksten = voorbeeld.Descendants("Item").ToList();
        if (teksten.Count < 2) throw new InvalidOperationException("Het sjabloon voor de labels is niet te lezen (geen twee tekstregels).");

        voorbeeld = new XElement(voorbeeld);
        ontwerpen.RemoveNodes();
        foreach (var label in labels)
        {
            var ontwerp = new XElement(voorbeeld);
            ZetId(ontwerp);
            var items = ontwerp.Descendants("Item").ToList();
            ZetTekst(items[0], label.Regel1);
            ZetTekst(items[1], label.Regel2);
            ontwerpen.Add(ontwerp);
        }

        var tekst = new StringBuilder();
        using (var w = new StringWriter(tekst))
        {
            w.NewLine = "\r\n";
            using var xw = System.Xml.XmlWriter.Create(w, new System.Xml.XmlWriterSettings { Indent = true, IndentChars = "  ", NewLineChars = "\r\n", OmitXmlDeclaration = true });
            doc.Save(xw);
        }
        return new UTF8Encoding(true).GetPreamble()
            .Concat(new UTF8Encoding(false).GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n" + tekst)).ToArray();
    }

    /// <summary>Een nieuw Id voor het ontwerp of het tekstvak (het eerste kind met de naam Id).</summary>
    private static void ZetId(XElement e) { if (e.Element("Id") is { } id) id.Value = Guid.NewGuid().ToString(); }

    /// <summary>De tekst van een tekstvak: hij staat er twee keer in (FixedContents en Contents/FixedValue/StringValue).</summary>
    private static void ZetTekst(XElement item, string tekst)
    {
        ZetId(item);
        if (item.Element("FixedContents") is { } vast) vast.Value = tekst;
        foreach (var waarde in item.Descendants("StringValue")) waarde.Value = tekst;
    }
}
