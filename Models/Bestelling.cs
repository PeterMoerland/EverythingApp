namespace EverythingApp.Models;

/// <summary>Eén bestelling in de lijst links.</summary>
/// <param name="Bv">Afkorting van de BV die bestelt (Orders.BvID, BestellingBv_MariaDB.sql); leeg = kolom ontbreekt.</param>
/// <param name="Klant">Klant van het project van de werkorder van de bestelling; leeg = geen werkorder of geen klant.</param>
/// <param name="Project">Projectnummer en omschrijving van dat project.</param>
public record BestelRegel(int Id, string Nummer, string Leverancier, string Omschrijving,
                          int Status, string StatusNaam, DateTime? Aangemaakt, decimal Totaal, string Bv = "", string Besteller = "",
                          string Klant = "", string Project = "")
{
    /// <summary>"Klant · project" voor de lijst; leeg als geen van beide bekend is.</summary>
    public string KlantProject => string.Join(" · ", new[] { Klant, Project }.Where(t => !string.IsNullOrWhiteSpace(t)));
}

/// <summary>Telefoonnummers van een leverancier (Relations) en van zijn contactpersonen (Contacts), voor het blok
/// Leverancier in het bestelscherm: handig om achter een bestelling aan te bellen.</summary>
public record LeverancierBereik(string Telefoon, string Mobiel, Dictionary<int, (string Telefoon, string Mobiel)> Contacten);

/// <summary>Een inkomende factuur die aan een bestelling gekoppeld is (Bestellingen ▸ tab Facturen).</summary>
/// <param name="Gekoppeld">Het deel van de factuur dat aan deze bestelling hangt (ex btw).</param>
public record BestelFactuur(int FactuurId, string Factuurnummer, DateTime? Factuurdatum, string Omschrijving,
                            decimal Gekoppeld, decimal BedragExBtw, decimal Btw, bool Goedgekeurd, bool Betaald)
{
    /// <summary>De bestanden bij de factuur (filestore soort 1), door het scherm erbij gezocht.</summary>
    public List<Bestand> Bestanden { get; set; } = new();
}

/// <summary>Een bestelling die te lang op Aanmaken of In bestelling staat (Bestellingen ▸ Niet doorgezet).</summary>
/// <param name="Sinds">Sinds wanneer in deze status (Aanmaken: aangemaakt; In bestelling: de laatste goedkeuring of aanvraag).</param>
/// <param name="Facturen">Aantal al gekoppelde inkomende facturen: dan is er zeker besteld.</param>
public record HangendeBestelling(int Id, string Leverancier, string Omschrijving, int Status, string StatusNaam,
                            DateTime? Aangemaakt, DateTime? Sinds, int Dagen, decimal Totaal,
                            int? BestellerId, string Besteller, int Regels, int Facturen, bool Gemaild);

/// <summary>Eén treffer bij het zoeken door de bestelregels (Bestellingen ▸ Zoeken in regels).</summary>
public record BestelregelTreffer(int OrderId, string Leverancier, string OrderOmschrijving, int Status, string StatusNaam,
                                 DateTime? Besteld, int RegelId, double Aantal, string Artikelcode, string Omschrijving,
                                 string MdeCode, decimal? Prijs, decimal? Totaal, string Opmerking, int? WerkorderId,
                                 string Werkorder = "", string Project = "", string Klant = "", string Besteller = "")
{
    public string Nummer => "PO-" + OrderId;
}

/// <summary>Eén regel van een bestelling (Orderitems).</summary>
public class Orderregel
{
    public int Id { get; set; }
    public int OrderId { get; set; }

    public double Aantal { get; set; }
    public int? EenheidId { get; set; }
    public string Artikelcode { get; set; } = "";
    public string Omschrijving { get; set; } = "";
    public string MdeCode { get; set; } = "";
    public DateOnly? Leverdatum { get; set; }
    public bool Asap { get; set; }

    public decimal? Schatprijs { get; set; }
    public decimal? Prijs { get; set; }
    public decimal? Korting { get; set; }
    public decimal? Totaal { get; set; }

    public string Opmerking { get; set; } = "";
    public bool MailBijLevering { get; set; }
    public int? WerkorderId { get; set; }

    /// <summary>Aantal bijlagen uit de filestore (StoreType 3).</summary>
    public int Bijlagen { get; set; }

    /// <summary>Wat er van deze regel al binnen is (OrderItemsDelivered).</summary>
    public double Geleverd { get; set; }

    public bool Compleet => Geleverd >= Aantal && Aantal > 0;

    /// <summary>
    /// Totaal zoals de database het rekent, of zelf uitgerekend als het leeg is.
    ///
    /// Let op: Discount staat als breuk in de tabel — 0,15 betekent 15% korting.
    /// Is er nog geen echte prijs, dan rekent de VBA met de schattingsprijs, en
    /// dat doen we hier ook.
    /// </summary>
    public decimal Regeltotaal
    {
        get
        {
            if (Totaal is not null) return Totaal.Value;
            return Bereken(Aantal, Prijs ?? Schatprijs, Korting);
        }
    }

    /// <summary>Eén plek voor de rekensom, zodat scherm en database niet uiteenlopen.</summary>
    public static decimal Bereken(double aantal, decimal? prijs, decimal? korting)
        => (decimal)aantal * (prijs ?? 0) * (1 - (korting ?? 0));

    /// <summary>Korting als percentage, want zo praat een mens erover.</summary>
    public decimal? KortingProcent
    {
        get => Korting is null ? null : Korting * 100m;
        set => Korting = value is null ? null : value / 100m;
    }
}

/// <summary>Een stap uit OrderState.</summary>
public record Bestelstatus(int Id, string Omschrijving, string Status, string Status2);

/// <summary>Een artikel gevonden bij Plakken uit klembord (Artikelen).</summary>
public record PlakArtikel(int Id, string FabriekCode, string Omschrijving, string Materiaal, decimal Gewicht, decimal Schatting);

/// <summary>
/// Wat een leverancier (Relations) wil bij Plakken uit klembord: welke bestandssoorten mee als bijlage
/// (ExportPDF/DXF/STP/STL) en de kiloprijzen en instelkosten voor de schatting.
/// </summary>
public record PlakLeverancier(bool Pdf, bool Dxf, bool Stp, bool Stl,
                              decimal KiloAlu, decimal KiloRvs, decimal KiloStaal, decimal Instelkosten)
{
    public static readonly PlakLeverancier Geen = new(false, false, false, false, 0, 0, 0, 0);

    /// <summary>De extensies (".pdf" enz.) die mee moeten, in vaste volgorde.</summary>
    public IEnumerable<string> Extensies()
    {
        if (Pdf) yield return ".pdf";
        if (Dxf) yield return ".dxf";
        if (Stp) yield return ".stp";
        if (Stl) yield return ".stl";
    }
}

/// <summary>
/// Wat een leverancier (Relations) standaard op een nieuwe bestelling zet, zoals FillInDefaults_Order in Access:
/// contactpersoon (OrderContact-id), taal (OrderLanguage), levertijd in dagen (OrderTime) en een ander afleveradres
/// (DefaultVerzendAdres + DefaultVerzendContact; daar wordt naar gevraagd). CC bij bestelling (CCbijBestelling +
/// CCmailadressBijBestelling) vroeg Access pas bij het versturen van de bestelling.
/// </summary>
public record LeverancierStandaard(int? ContactId, int? Taal, int Levertijd,
                                   int? AfleverId, string AfleverNaam, string AfleverPlaats, int? AfleverContactId,
                                   bool Cc, string CcAdres)
{
    /// <summary>
    /// Standaard leverdatum: de volgende werkdag, plus de levertijd min één (zoals Access: OrderTime 0 = volgende werkdag).
    /// Access telde vanaf zondag twee dagen en vanaf zaterdag drie; hier is het gewoon de eerstvolgende maandag t/m vrijdag.
    /// </summary>
    public DateOnly Leverdatum(DateOnly vandaag)
    {
        var d = vandaag.AddDays(1);
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        return Levertijd <= 0 ? d : d.AddDays(Levertijd - 1);
    }

    public bool HeeftAfleveradres => AfleverId is not null;
    public string AfleverTekst => AfleverPlaats.Length > 0 ? $"{AfleverNaam} in {AfleverPlaats}" : AfleverNaam;
}

/// <summary>Wie een bestelling mag goedkeuren en tot welk bedrag (Werknemers.GoedkeurTarief, Directie).</summary>
public record Goedkeurder(int Id, string Naam, string Afkorting, decimal Tarief, bool Directie);

/// <summary>Wat Volgende van een bestelling moet weten (zie Services/BestelFlow.cs).</summary>
public record BestelFlowInfo(int Status, int? WerkorderId, int? LeverancierId, string Leverancier, int? BesteldDoor,
                             int? PmId, string PmNaam, decimal MinimumOrder, decimal Orderkosten, decimal NextDayFee,
                             bool DirectGeleverd, bool MeldingBijLevering);

/// <summary>Een bestelling die op goedkeuring wacht (bel in de bovenbalk).</summary>
public record TeKeurenOrder(int OrderId, int Status, string Leverancier, string Omschrijving, decimal Totaal,
                            string Besteller, string Werkorder, string Project, DateTime? Sinds);

// ---- mail naar de leverancier: offerteaanvraag (PI-) en bestelling (PO-), zie Services/BestelMail.cs ----

/// <summary>Een regel in de mail (query Order_items in Access).</summary>
public record BestelMailRegel(double Aantal, string Eenheid, string Artikel, string Oc, string Omschrijving,
                              DateOnly? Leverdatum, decimal Prijs, decimal Korting)
{
    /// <summary>Nog geen echte prijs (alleen een schatting of niets): op PO en in de mail een leeg prijsvak, nooit € 0,00
    /// en nooit de schatting (wens Jan en Niek 22-12-2026).</summary>
    public bool ZonderPrijs => Prijs == 0;
}

/// <summary>Een bijlage van een orderregel (FileStore StoreType 3); verouderd = er is een nieuwere versie bij het artikel.</summary>
public record BestelMailBijlage(int FileStoreId, string Naam, string Regel, long Grootte, bool Verouderd);

/// <summary>Wie de mail ondertekent (Werknemers; een niet-persoon valt terug op de besteller).</summary>
/// <param name="Functie">Werknemers_Functie (voor de officiële inkoopopdracht).</param>
/// <param name="Id">Werknemer-id (voor de handtekening op de inkoopopdracht); 0 = onbekend.</param>
public record BestelMailAfzender(string Naam, string Mobiel, string Mail, string Functie = "", int Id = 0);

/// <summary>Alles voor de mail aan de leverancier.</summary>
public record BestelMailGegevens(
    int OrderId, int Status, bool Engels,
    int? ContactId, string ContactNaam, string ContactMail, string Aanhef,
    int? LeverancierId, string Leverancier, bool OcCodes, int? OfferteContactId, int? OrderContactId, bool Cc, string CcAdres,
    string Opmerking,
    int? AfleverId, string AfleverNaam, string AfleverAdres, string AfleverPostcode, string AfleverPlaats, string AfleverTav,
    List<BestelMailRegel> Regels, List<BestelMailBijlage> Bijlagen, BestelMailAfzender Afzender, string Bedrijfsregel,
    // BV die bestelt (wens gebruiker 10-11-2026): naam onder de ondertekening; Factuuradres alleen als het niet de
    // standaard-BV (MDE Automation) is, zodat de leverancier aan de juiste BV factureert.
    string BvNaam = "MDE Automation B.V.", string Factuuradres = "",
    // Officiële inkoopopdracht (PDF, Services/InkoopOrderPdfService): de BV voor kop en logo, en of deze leverancier
    // hem standaard bij de bestelling krijgt (Relations.GenereerOfficieleOrder, zoals Access).
    int BvId = 0, bool OfficieleOrder = false)
{
    /// <summary>PO en mail zonder de kolommen prijs, korting en totaal (wens Jan en Niek 22-12-2026; zoals in Access).</summary>
    public bool ZonderPrijzen { get; init; }

    /// <summary>Standaard zonder prijzen als minstens één regel nog geen echte prijs heeft.</summary>
    public bool StandaardZonderPrijzen => Regels.Any(r => r.Aantal != 0 && r.ZonderPrijs);
}
