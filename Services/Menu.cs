namespace EverythingApp.Services;

/// <summary>Eén menu-item (knop uit het Access-lint).</summary>
/// <param name="Label">Wat de gebruiker ziet.</param>
/// <param name="Url">Adres in de app; leeg = nog niet gemigreerd.</param>
/// <param name="Recht">Kolomnaam in Werknemers die dit item vrijgeeft; leeg = voor iedereen.</param>
/// <param name="Icoon">Lucide-icoon (wwwroot/iconen) voor de tegel; leeg = het icoon van de module.</param>
public record MenuItem(string Label, string Url = "", string? Recht = null, string? Icoon = null)
{
    public bool Klaar => !string.IsNullOrWhiteSpace(Url);

    /// <summary>
    /// Aangekondigd: het scherm is er nog niet, maar de tegel staat er al, grijs en niet aan te klikken, met "volgt"
    /// eronder (wens Peter 4-12-2026, Omron Servo Configurator). Zonder dit is een item zonder Url onzichtbaar.
    /// </summary>
    public bool Volgt { get; init; }
}

/// <summary>Groep binnen een module (de vakjes in het Access-lint).</summary>
public record MenuGroep(string Naam, params MenuItem[] Items);

/// <summary>Module = tabblad uit het Access-lint.</summary>
public record MenuModule(string Sleutel, string Naam, string Icoon, params MenuGroep[] Groepen)
{
    /// <summary>
    /// Onderliggende modules. Heeft een module die, dan wordt hij in de zijbalk een
    /// klapper met een pijltje in plaats van een link: je kiest een van de kinderen.
    /// Elk kind heeft zijn eigen landingspagina met tegels.
    /// </summary>
    public MenuModule[] Onder { get; init; } = Array.Empty<MenuModule>();

    public bool HeeftOnder => Onder.Length > 0;

    /// <summary>
    /// Rechtstreeks adres in plaats van een landingspagina met tegels. Voor modules
    /// die uit één scherm bestaan dat je vaak gebruikt — dan scheelt het een klik.
    /// </summary>
    public string? Url { get; init; }

    /// <summary>
    /// Opent als zwevend venster boven het huidige scherm in plaats van een eigen pagina (Gebouwbeheer: even
    /// tussendoor het licht of het volume regelen zonder je werk te verlaten). De pagina op Url blijft bestaan.
    /// </summary>
    public bool Venster { get; init; }

    /// <summary>Een adres buiten deze app (http of https): de link opent in een nieuw tabblad (WorkshopFlow, 16-12-2026).</summary>
    public bool Extern => Url is { } u && (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    public string Adres => string.IsNullOrWhiteSpace(Url) ? $"module/{Sleutel}" : Extern ? Url! : Url!.TrimStart('/');
}

/// <summary>
/// De navigatie van de app, één-op-één afgeleid van het Access-lint.
/// Nieuwe schermen aanzetten = hier een Url invullen. Rechten regelen = Recht invullen
/// (kolomnaam in Werknemers); zonder dat recht is het item onzichtbaar.
/// </summary>
public static class Menu
{
    public static readonly MenuModule[] Modules =
    {
        new("werknemers", "Werknemers", "id-badge",
            new MenuGroep("Onderhoud",
                new MenuItem("Werknemers bekijken/wijzigen", "/werknemers", Icoon: "users"),
                new MenuItem("Mijn pincode (werkplekken)", "/mijn-pincode", Icoon: "key-round")),
            new MenuGroep("Overzichten",
                new MenuItem("Verjaardagen", "/werknemers/kalender/verjaardagen", Icoon: "cake"),
                new MenuItem("Jubilea", "/werknemers/kalender/jubilea", Icoon: "award")),
            // Verlof: vrije dagen aanvragen, beoordelen en een kalender van wie er weg is (wens gebruiker 28-11-2026).
            // Als tegel hier (keuze gebruiker); het menu Werknemers staat op een werkplek uit, het adres /verlof niet.
            new MenuGroep("Verlof",
                new MenuItem("Verlof aanvragen en kalender", "/verlof", Icoon: "tree-palm")),
            new MenuGroep("Lunch",
                new MenuItem("Broodjes bestellen (Kaeswienkeltje)", "/broodjes", Icoon: "sandwich"))),

        new("relaties", "Relaties", "users",
            new MenuGroep("Onderhoud",
                new MenuItem("Relaties (klanten en leveranciers)", "/relaties", Icoon: "building-2"),
                new MenuItem("Bezoekverslagen", "/relaties/bezoekverslagen", Icoon: "notebook-pen"),
                new MenuItem("Welkomstscherm hal", "/relaties/welkomstscherm", "Budgetverantwoordelijke", Icoon: "monitor"),
                // tarieven, marges en productprijzen per klant (9-12-2026; was de tegel Tariefafspraken zonder scherm)
                new MenuItem("Prijsafspraken", "/relaties/prijsafspraken", "Verkoop", Icoon: "handshake"),
                new MenuItem("Geheimhoudingsovereenkomsten", "/relaties/nda", Icoon: "file-lock"))),

        new("projecten", "Projecten", "folder",
            new MenuGroep("Formulieren",
                new MenuItem("Projecten en werkorders", "/projecten", Icoon: "folder-kanban"),
                new MenuItem("Urenregistratie", "/", Icoon: "clock"),
                new MenuItem("Uren omboeken", Icoon: "arrow-left-right"),
                new MenuItem("Declaraties", Icoon: "receipt"),
                new MenuItem("Kilometers", Icoon: "car"),
                new MenuItem("Materialen", Icoon: "package"),
                new MenuItem("Todo", Icoon: "list-todo")),
            new MenuGroep("Offertes en calculaties",
                new MenuItem("Offertes wijzigen", "/projecten/offertes", Icoon: "file-pen"),
                new MenuItem("Calculaties", "/projecten/calculaties", Icoon: "calculator"),
                // stond tot 13-11-2026 onder Bestellingen; het adres is gebleven (links en favorieten)
                new MenuItem("Verkooporders", "/bestellingen/verkooporders", "Verkoop", Icoon: "receipt-text"),
                // open orderregels per BV op toegezegde datum (orders tussen MDE en MPR, 19-12-2026)
                new MenuItem("Te leveren", "/bestellingen/televeren", "Verkoop", Icoon: "truck")),
            // De oude Projectplanning (Planning.razor) stond hier tot 25-11-2026; vervangen door het eigen menu Planning
            // (/planbord). Het oude adres /planning opent nu de nieuwe planning.
            new MenuGroep("Rapporten",
                new MenuItem("Overzicht per periode", Icoon: "calendar-range"),
                new MenuItem("Weekoverzicht uren per werknemer", Icoon: "calendar-days"),
                // de uren van een project per werkorder (punt van Arjen 18-12-2026): Services/UrenOverzicht.cs
                new MenuItem("Project uren overzicht", "/projecten/urenoverzicht", Icoon: "chart-column"),
                new MenuItem("Urenoverzicht kruistabel", Icoon: "table"),
                new MenuItem("WBSO-uren", Icoon: "flask-conical"),
                new MenuItem("Nacalculatie", "/financien/nacalculatie", "Financial", Icoon: "calculator"))),

        // Service: bij een storing zien wie aan het project werkte (verzoek van Michiel, 11-11-2026).
        // Sinds 18-12-2026 via een pagina met tegels (wens Peter: er komt een tweede functie onder Service); een nieuwe
        // functie = hier een MenuItem erbij. Het adres /service zelf is gebleven (links, favorieten, wiki).
        new("service", "Service", "life-buoy",
            new MenuGroep("Service",
                new MenuItem("Wie werkte eraan?", "/service", Icoon: "life-buoy"),
                // Storingslog (opzet van Stefan, ingebouwd 18-12-2026): Services/Storingslog.cs
                new MenuItem("Storingen", "/service/storingen", Icoon: "triangle-alert"))),

        // Activity board: per project problemen op prioriteit en activiteiten op een kanbanbord (spec Freek Moerland).
        new MenuModule("activityboard", "Activity board", "kanban") { Url = "/activityboard" },

        // Planning: groepen met activiteiten op een tijdbalk, overgezet uit Tom's Planner (wens gebruiker 25-11-2026).
        // Direct onder het Activity board (wens gebruiker 25-11-2026; stond eerst onderaan, boven de Wiki).
        new MenuModule("planning", "Planning", "chart-gantt") { Url = "/planbord" },

        new("artikelen", "Artikelen", "package",
            new MenuGroep("Onderhoud",
                new MenuItem("Artikelen", "/artikelen", Icoon: "package"),
                new MenuItem("Samenstellingen", "/artikelen/samenstellingen", Icoon: "boxes"),
                // de export uit Inventor als boom, alleen kijken (wens gebruiker 25-11-2026)
                new MenuItem("Inventor-boom", "/artikelen/inventor-boom", Icoon: "folder-tree"),
                // Maakdelen staat sinds 8-12-2026 in Artikelen zelf (filter Alles | Koopdelen | Maakdelen); /maakdelen stuurt door
                new MenuItem("Artikelgroepen", Icoon: "folder-tree"),
                new MenuItem("Artikelsamenstellingen", Icoon: "layers"),
                // Excel-lijst van een leverancier filteren en er in één keer artikelen van maken (wens Peter 8-12-2026)
                new MenuItem("Prijslijsten leveranciers", "/artikelen/leverancierslijst", Icoon: "tags")),
            // prijzen van bestaande artikelen bijwerken uit de bron van de leverancier (wens Peter 8-12-2026)
            new MenuGroep("Prijsonderhoud",
                new MenuItem("Solar-prijzen", "/artikelen/solar-prijzen", Icoon: "package"),
                new MenuItem("BJC-prijzen", "/artikelen/bjc-prijzen", Icoon: "tags"),
                // oude bestelnummers van BJC vervangen door hun Mavis-nummers (wens Peter 8-12-2026)
                new MenuItem("BJC-nummers", "/artikelen/bjc-nummers", Icoon: "hash")),
            new MenuGroep("Rapporten",
                new MenuItem("Laatst bestelde artikelen", Icoon: "history"))),

        // Voorraad: lokaties en dragers (krat, pallet) als boom, en straks de mutaties.
        new("voorraad", "Voorraad", "archive",
            new MenuGroep("Voorraad",
                // Inboeken, uitboeken en verplaatsen gebeuren in Artikelvoorraad zelf; de losse tegels (die naar
                // hetzelfde scherm wezen) zijn op verzoek van de gebruiker weggehaald (19-10-2026).
                new MenuItem("Artikelvoorraad", "/voorraad/artikelen", Icoon: "warehouse")),
            new MenuGroep("Lokaties",
                new MenuItem("Dragers", "/voorraad/dragers", Icoon: "container"),
                new MenuItem("Lokatiestructuur", "/voorraad/lokatiestructuur", Icoon: "network"),
                new MenuItem("Lokaties", "/voorraad/lokaties", Icoon: "map-pin"))),
            // Voorraadstand staat in Financiën ▸ Rapporten (kostprijzen); de grijze tegel hier is weg (19-10-2026).

        new("bestellingen", "Bestellingen", "shopping-cart",
            new MenuGroep("Inkoop",
                new MenuItem("Bestellingen", "/bestellingen", Icoon: "shopping-cart"),
                new MenuItem("Orderbatch", "/orderbatch", Icoon: "package-plus"),
                new MenuItem("Scannen (telefoon)", "/scannen", Icoon: "scan-barcode"),
                // je eigen bestellingen die te lang op Aanmaken of In bestelling staan (verzoek 13-11-2026)
                new MenuItem("Niet doorgezet", "/bestellingen/niet-doorgezet", Icoon: "hourglass")),
            new MenuGroep("Ontvangst",
                new MenuItem("Materiaal inboeken", "/bestellingen/ontvangst", Icoon: "package-check"),
                new MenuItem("Scan bestelling", Icoon: "scan-line")),
            new MenuGroep("Verzenden",
                new MenuItem("Pakbonnen", "/bestellingen/pakbonnen", Icoon: "truck")),
            new MenuGroep("Rapporten",
                // per project wat besteld is en wat nog open staat, zoals in Access (wens Leon 14-12-2026)
                new MenuItem("Besteld / openstaand", "/bestellingen/onderdelen", Icoon: "clipboard-list"))),

        new("producten", "Producten", "box",
            new MenuGroep("Onderhoud",
                new MenuItem("Producten en serienummers", "/producten", Icoon: "barcode"),
                new MenuItem("Opbouw", Icoon: "hammer"),
                new MenuItem("Samenstelling", Icoon: "component")),
            new MenuGroep("Overzichten",
                new MenuItem("Todo-overzicht", "/producten/todo", Icoon: "list-checks"),
                // productieorders MPR uit orderregels en gewenste voorraad (orders tussen MDE en MPR, stap 3, 21-12-2026)
                new MenuItem("Productieplanning", "/producten/productieplanning", Icoon: "factory"))),

        // Productie: halffabricaten (prints, motoren, kabels) opbouwen, uitlezen,
        // programmeren en testen; producten opbouwen en duurtesten — gekoppeld aan
        // de exemplaren in Producten. (Motoren gaan via Half-fabricaten; het scherm
        // /productie/motor bestaat nog als rechtstreekse ingang.)
        // HET MENU PRODUCTIE IS WEG (wens gebruiker 26-11-2026). De schermen zelf bestaan nog en zijn op hun adres te
        // bereiken: /productie/test-pcb (Half-fabricaten), /productie/product (Producten), /productie/drivetypen
        // (Controllertypen en firmware). EtherCAT IO staat tijdelijk onder Beheer ▸ Test.

        // Tools is zelf geen pagina maar een klapper; de drie pakketten eronder
        // hebben elk hun eigen landingspagina met tegels.
        new("tools", "Tools", "wrench")
        {
            Onder = new[]
            {
                new MenuModule("inventor", "Inventor", "ruler",
                    new MenuGroep("Onderhoud",
                        new MenuItem("Behandelingen", "/beheer/tabel/inventor-behandelingen", Icoon: "paint-bucket"),
                        new MenuItem("Bewerkingen", "/beheer/tabel/inventor-bewerkingen", Icoon: "wrench"),
                        new MenuItem("BOM", Icoon: "list-tree")),
                    new MenuGroep("Weergave",
                        new MenuItem("3D-viewer (STEP)", "/viewer", Icoon: "box")),
                    new MenuGroep("Installeren",
                        new MenuItem("Add-in installeren", "/tools/inventor-addin", Icoon: "download"))),

                // de werkplek-agent (uitlezen, programmeren, testen); hier en niet onder Productie, want dat menu
                // verschijnt pas als er al een agent draait
                new MenuModule("mde-agent", "MDE Agent", "plug-zap",
                    new MenuGroep("Installeren",
                        new MenuItem("MDE Agent installeren", "/tools/mde-agent", Icoon: "download")))
                { Url = "/tools/mde-agent" },

                // een .sep-bestand openen en de componenten en de stuklijst bekijken (proef, wens Peter 3-12-2026)
                new MenuModule("see-electrical", "See Electrical", "zap",
                    new MenuGroep("Project",
                        new MenuItem("Project bekijken (.sep)", "/tools/see-electrical", Icoon: "zap")))
                { Url = "/tools/see-electrical" },

                // Label (wens Peter 4-12-2026, voorlopig hier): labelbestanden (.lblx) maken voor NiceLabel, het
                // pakket bij de Altec-labelprinter. Nu alleen de serienummers voor printplaten.
                new MenuModule("label", "Labels", "tags",
                    new MenuGroep("Labels",
                        new MenuItem("PCB-serienummers", "/tools/label/pcb", Icoon: "tag"))),

                // Configurator (wens Peter 4-12-2026): een eigen scherm met tegels voor de configuratoren. Nu de
                // kabelconfigurator (kabels op maat voor de kabelleverancier LDZY, 13-11-2026) en de Omron Servo
                // Configurator (1S-servoselector, 4-12-2026). Zonder eigen adres: de landingspagina met tegels.
                new MenuModule("configurator", "Configurator", "sliders-horizontal",
                    new MenuGroep("Configuratoren",
                        new MenuItem("Kabelconfigurator", "/tools/kabelconfigurator", Icoon: "cable"),
                        new MenuItem("Omron Servo Configurator", "/tools/servoconfigurator", Icoon: "rotate-cw")),
                    new MenuGroep("Beheer",
                        // de eigen lijst van connectortypes (algemene beheertabel); ook te openen vanuit de configurator
                        new MenuItem("Connectortypes (kabels)", "/beheer/tabel/kabel-connectoren", Icoon: "plug-zap"))),

                // .md-bestanden uit Claude bij een project, met versies (wens van Arnold 24-11-2026). Zichtbaar met
                // MagEngineering (MainLayout): het recht Engineering of Directie.
                new MenuModule("claude-shares", "Claude Shares", "file-text",
                    new MenuGroep("Claude Shares",
                        new MenuItem("Claude Shares", "/tools/claude-shares", "Engineering", Icoon: "file-text")))
                { Url = "/tools/claude-shares" },

                // Licentiecodes maken: een tegel per product, als eerste M-Pede Robotics (wens gebruiker 25-11-2026).
                // Zichtbaar met MagLicenties (MainLayout): het recht Licenties of Directie.
                new MenuModule("licenties", "Licenties", "key-round",
                    new MenuGroep("Licenties",
                        new MenuItem("Licenties", "/tools/licenties", "Licenties", Icoon: "key-round")))
                { Url = "/tools/licenties" },

                // De vaste IP-adressen: ook hier, want het menu Beheer is alleen voor Directie en wie het recht Netwerk heeft
                // (bv. Gerard) kwam er anders niet bij (vraag gebruiker 23-11-2026). Zichtbaar met MagNetwerk (MainLayout).
                new MenuModule("netwerk", "Netwerk", "network",
                    new MenuGroep("Netwerk",
                        new MenuItem("Netwerk (IP-adressen)", "/beheer/netwerk", "Netwerk", Icoon: "network")))
                { Url = "/beheer/netwerk" },

                // 3D printen (wens Peter 9-12-2026, onder Tools): de opdrachten bij JLC3DP via hun API (Services/Jlc3dp.cs)
                new MenuModule("3dprinten", "3D printen", "printer",
                    new MenuGroep("JLC3DP",
                        // één tegel: lopend en verzonden staan samen in één lijst (wens Peter 10-12-2026)
                        new MenuItem("JLC3DP orders", "/3dprinten/jlc3dp", Icoon: "printer"))),

                new MenuModule("fusion", "Fusion", "cpu",
                    new MenuGroep("Bewerkingen",
                        new MenuItem("Converteer naar CAM", "/tools/fusion-cam", "Fusion", Icoon: "drill")),
                    new MenuGroep("Componenten",
                        new MenuItem("Eurocircuits", "/tools/ec-componenten", "Fusion", Icoon: "circuit-board"),
                        new MenuItem("JLCPCB", "/tools/jlc-componenten", "Fusion", Icoon: "microchip")),
                    new MenuGroep("Installeren",
                        new MenuItem("Add-in installeren", "/tools/fusion-addin", "Fusion", Icoon: "download"))),

                // WorkshopFlow van Arie (werkplaatstekeningen met 3D): een eigen site op dezelfde server, opent in een
                // nieuw tabblad (wens Peter 16-12-2026). Het adres met het geldige certificaat; zodra https op
                // workshop.mde-automation.nl werkt, kan dat hier.
                new MenuModule("workshop", "Workshop", "box") { Url = "https://everything.mde-automation.nl/MDE/workshopflow/" },
            }
        },

        new("financien", "Financiën", "cash",
            new MenuGroep("Facturen",
                new MenuItem("Inkomende facturen", "/financien/facturen", "Financial", Icoon: "file-down"),
                new MenuItem("Uitgaande facturen", "/financien/uitgaande-facturen", "Financial", Icoon: "file-up"),
                new MenuItem("Te laat betaald", "/financien/te-laat", "Financial", Icoon: "clock-alert"),
                new MenuItem("Basecone", "/financien/basecone", "Financial", Icoon: "cloud-upload"),
                new MenuItem("Tarieven berekenen", "/financien/tarieven", "Financial", Icoon: "calculator"),
                new MenuItem("PO klant", "/financien/po-klant", "Financial", Icoon: "file-check"),
                new MenuItem("Nacalculatie", "/financien/nacalculatie", "Financial", Icoon: "calculator"),
                new MenuItem("Maandoverzicht", Icoon: "calendar")),
            new MenuGroep("Goedkeuren",
                new MenuItem("Facturen goedkeuren", "", "MagFacturenGoedkeuren", Icoon: "badge-check")),
            new MenuGroep("Bank",
                new MenuItem("Banktransacties", "/financien/banktransacties", Icoon: "landmark"),
                new MenuItem("Bankrekeningen", "/financien/bankrekeningen", "Financial", Icoon: "wallet"),
                new MenuItem("Betalingen klaarzetten", "/financien/betalingen-klaarzetten", "Financial", Icoon: "send"),
                new MenuItem("Grootboekrekeningen", "/financien/grootboekrekeningen", "Financial", Icoon: "list-tree")),
            new MenuGroep("Rapporten",
                new MenuItem("Rapportage facturatie", Icoon: "chart-line"),
                new MenuItem("Vaste lasten", "/financien/vaste-lasten", "Financial", Icoon: "repeat"),
                new MenuItem("Voorraadstand", "/financien/voorraadstand", "Financial", Icoon: "warehouse")),
            // Analyse: overzichten en hulpmiddelen om mee te rekenen; hier komen ook de tools van een collega bij
            new MenuGroep("Analyse",
                new MenuItem("Liquiditeitsoverzicht", "/financien/liquiditeit", "Financial", Icoon: "trending-up"),
                new MenuItem("Vragen aan AI", "/financien/analyse", "Financial", Icoon: "sparkles")),
            // Eigen BV's en hun aandeelhouders (9-11-2026, voorbereiding op meerdere BV's)
            new MenuGroep("Organisatie",
                new MenuItem("BV-structuur", "/financien/bv-structuur", "Financial", Icoon: "network"),
                new MenuItem("Verzekeringen", "/financien/verzekeringen", "Financial", Icoon: "shield-check"))),

        // Gebouwbeheer praat met de PLC: licht, zonwering, compressor en verbruik.
        new("gebouw", "Gebouwbeheer", "building")
        {
            Onder = new[]
            {
                new MenuModule("verlichting", "Verlichting", "bulb") { Url = "/gebouw/verlichting", Venster = true },

                new MenuModule("zonwering", "Zonwering", "sun") { Url = "/gebouw/zonwering", Venster = true },

                new MenuModule("compressor", "Compressor", "gauge") { Url = "/gebouw/compressor", Venster = true },

                new MenuModule("sonos", "Sonos", "volume") { Url = "/gebouw/sonos", Venster = true },

                new MenuModule("cameras", "Camera's", "camera") { Url = "/gebouw/cameras", Venster = true },

                new MenuModule("alarm", "Alarm", "shield") { Url = "/gebouw/alarm", Venster = true },

                // Verwarming (Peter 27-11-2026): de Tado-thermostaten per ruimte (Services/TadoKoppeling.cs)
                new MenuModule("verwarming", "Verwarming", "heater",
                    new MenuGroep("Thermostaten",
                        new MenuItem("Tado", "/gebouw/tado", Icoon: "thermometer"))),

                // Energie (wens gebruiker 28-11-2026): stroom en gas uit de slimme meter, met historie en kosten
                // (Services/EnergieMeter.cs). Een eigen pagina, geen zwevend venster: de grafieken hebben de ruimte nodig.
                new MenuModule("energie", "Energie", "flash") { Url = "/gebouw/energie" },
            }
        },

        new("beheer", "Beheer", "settings",
            new MenuGroep("Tabellen",
                new MenuItem("Functies", "/beheer/functies", Icoon: "briefcase"),
                new MenuItem("Activiteiten", "/beheer/tabel/activiteiten", Icoon: "activity"),
                new MenuItem("Gebeurtenissoorten", "/beheer/tabel/gebeurtenissoorten", Icoon: "tags"),
                new MenuItem("Pastypes", "/beheer/tabel/pastypes", Icoon: "credit-card"),
                new MenuItem("Projectrollen", "/beheer/tabel/projectrollen", Icoon: "user-cog"),
                new MenuItem("Tariefsoorten", Icoon: "euro")),   // staat voorlopig vast
            new MenuGroep("Instellingen",
                new MenuItem("Algemene instellingen", "/beheer/instellingen", Icoon: "settings"),
                // alle kostprijzen naar de hoogste leveranciersprijs, met overzicht (wens Peter 8-12-2026)
                new MenuItem("Prijzen bijwerken", "/beheer/prijzen", "Directie", Icoon: "euro"),
                // de vakantieperiodes van het bedrijf per jaar: lichtrode band in de Planning (punt van Freek 14-12-2026)
                new MenuItem("Bedrijfsvakantie", "/beheer/bedrijfsvakantie", Icoon: "tree-palm"),
                new MenuItem("Labelprinter (deze pc)", "/beheer/labelprinter", Icoon: "printer"),
                // gesproken meldingen op de Sonos-speakers: nu (PA) en op vaste tijden (wens gebruiker 13-11-2026)
                new MenuItem("Omroep (Sonos)", "/beheer/omroep", Icoon: "bell-ring")),
            new MenuGroep("Verbeteren",
                new MenuItem("Verbeterverzoeken (💡)", "/verbeterverzoeken", Icoon: "lightbulb"),
                new MenuItem("Wat is er nieuw", "/nieuw", Icoon: "star")),
            new MenuGroep("Systeem",
                new MenuItem("Verbinding & schema", "/diag", Icoon: "database"),
                new MenuItem("Filestore", "/beheer/filestore", Icoon: "hard-drive"),
                // Hyper Backup op de Synology NAS: stand per taak en de berichten van de NAS (wens Directie 25-11-2026)
                new MenuItem("Backups (NAS)", "/beheer/backups", Icoon: "database-backup"),
                new MenuItem("Computers", "/beheer/computers", Icoon: "computer"),
                // de vaste IP-adressen per groep (uit Access); alleen met het recht Netwerk of Directie
                new MenuItem("Netwerk (IP-adressen)", "/beheer/netwerk", "Netwerk", Icoon: "network"),
                new MenuItem("Werkplekken", "/beheer/werkplekken", Icoon: "laptop"),
                new MenuItem("Nieuwe versie aankondigen", "/beheer/onderhoud", Icoon: "megaphone")),
            // tijdelijk hier, nu het menu Productie weg is (wens gebruiker 26-11-2026)
            new MenuGroep("Test",
                new MenuItem("EtherCAT IO", "/productie/ethercat-io", Icoon: "cable"))),

        // Wiki: ruimtes met artikelen (opzet Freek, fase 1 op 25-11-2026); voor iedereen te lezen.
        // Helemaal onderaan in de lijst (wens gebruiker 25-11-2026).
        new MenuModule("wiki", "Wiki", "book-open") { Url = "/wiki" },
    };

    /// <summary>Alle modules, inclusief de onderliggende (Tools ▸ Inventor enzovoort).</summary>
    public static IEnumerable<MenuModule> Alle()
        => Modules.SelectMany(m => new[] { m }.Concat(m.Onder));

    public static MenuModule? Zoek(string? sleutel) =>
        Alle().FirstOrDefault(m => string.Equals(m.Sleutel, sleutel, StringComparison.OrdinalIgnoreCase));

    /// <summary>De module waaronder deze hangt, of null als het er zelf een is.</summary>
    public static MenuModule? Boven(string? sleutel) =>
        Modules.FirstOrDefault(m => m.Onder.Any(o =>
            string.Equals(o.Sleutel, sleutel, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Alle items met een werkend adres — voor het Ctrl+K-zoekpalet.</summary>
    public static IEnumerable<(string Module, MenuItem Item)> WerkendeItems() =>
        Alle().SelectMany(m => m.Groepen.SelectMany(g => g.Items)
                                        .Where(i => i.Klaar)
                                        .Select(i => (m.Naam, i)));
}
