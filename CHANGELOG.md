# Wat is er nieuw

Wijzigingen in de MDE-app, per dag, met de nieuwste dag bovenaan. De datum is de dag waarop de wijziging gemaakt is; in de
app staat hij meestal dezelfde of de volgende werkdag. Ideeën of fouten? Gebruik het lampje 💡 bovenin.

Opbouw van een regel: `- **Onderdeel** — Nieuw/Verbeterd/Opgelost: wat er veranderd is (verzoek van …)`.

## 5-12-2026

- **Uitgaande facturen** — Verbeterd: het paneel rechts met de gekozen factuur (regels, betalingen, documenten) loopt mee als je door de lijst naar beneden scrolt, en verdwijnt dus niet meer uit beeld. Geldt ook voor Inkomende facturen (verzoek van Edwin)
- **Projecten** — Verbeterd: het scherm onthoudt nu ook welk project het laatst open stond, net als het klantfilter. Kom je terug op Projecten, dan staat dat project weer voor je. Het kruisje naast de filters wist het (verzoek van Peter)
- **Projecten ▸ werkorder ▸ Materiaal** — Nieuw: **reserveren uit voorraad**. Ligt er van een artikel met een tekort nog vrije voorraad (status Nieuw), dan reserveer je die met het plusje in de kolom Gereserveerd, of in één keer met **Reserveer wat er ligt**. Wat gereserveerd is telt niet meer als tekort en gaat dus niet naar de orderbatch. Loslaten kan met het kruisje. Boek je het artikel daarna uit op de werkorder, dan verhuist het aantal vanzelf naar Uit voorraad (verzoek van Peter)
- **Voorraad ▸ Artikelvoorraad** — Nieuw: bij een artikel zie je wat er voor welke werkorder gereserveerd is en wat er nog vrij is. Boek je meer uit dan er vrij is, dan krijg je een waarschuwing met de werkorders erbij; uitboeken kan wel (verzoek van Peter)
- **Projecten ▸ werkorder ▸ Materiaal** — Nieuw: de materiaallijst vullen **uit Inventor** (een export van de knop Stuklijst) en **uit SEE Electrical** (het .sep-bestand). Je krijgt eerst een concept te zien: wat er nieuw is, meer of minder wordt of vervalt ten opzichte van de vorige keer. Wat nog geen artikel heeft, koppel je aan een artikel (de code wordt onthouden) of negeer je. Pas na **Goedkeuren** verandert de lijst; handmatige regels blijven altijd staan. Opnieuw inlezen na een wijziging geeft een volgende versie. Zit een samenstelling vaker in de werkorder, vul dan het aantal keer in. Per artikel klap je uit in welke sub-assemblage of kast het zit (verzoek van Peter)
- **Projecten ▸ werkorder** — Nieuw: het tabblad **Materiaal**, de materiaallijst van de werkorder. Zet er de artikelen op die nodig zijn en je ziet per artikel wat er aangevraagd, besteld, binnen en uit voorraad gehaald is, en wat er nog mist. Het tekort zet je met één klik in de orderbatch. Wat al besteld is maar niet op de lijst staat, neem je over. De lijst rekent met de inkoopprijs van het artikel; met **Prijzen bevriezen** leg je bij opdracht de prijzen vast als begroting. Vullen vanuit Inventor en SEE Electrical volgt (verzoek van Peter)

## 4-12-2026

- **Planning** — Verbeterd: de Directie kan weer een nieuwe export uit Tom's Planner overzetten (knop **Tom's Planner overzetten…**), ook als de planning al gevuld is. De export vervangt de planning, maar kleuren, koppelingen met project, werkorder of klant en de gekoppelde werknemers blijven staan waar de rij in het bestand terugkomt; de voorvertoning zegt hoeveel (verzoek van Peter)
- **Tools ▸ Labels** — Nieuw (voorlopig hier): **PCB-serienummers**. Kies een halffabricaat (dat geeft het artikelnummer), het eerste serienummer en het aantal; **Genereer bestand** downloadt een `.lblx` voor NiceLabel, voor de Altec-labelprinter (labels van 15 × 8 mm, drie op een rij, met P/N en S/N). Het eerste serienummer wordt voorgesteld: het hoogste dat al in Producten staat plus één (verzoek van Peter)
- **Tools ▸ Configurator** — Nieuw: de **Omron Servo Configurator** (1S-serie). Beantwoord per as de vragen (voeding, toerental, vermogen of koppel, rem, as, oliedichting, veiligheid, netfilter, kabellengte) en je krijgt de typenummers van motor, drive, netfilter en kabels, met de aandachtspunten erbij. Assen gaan op een stuklijst die je in één keer kopieert; de lijst blijft op je pc bewaard (verzoek van Peter)
- **Tools** — Nieuw: het menu **Configurator** met de configuratoren bij elkaar. De **Kabelconfigurator** staat nu daar (het losse menu Kabelconfigurator is weg; het adres is hetzelfde gebleven), en de **Omron Servo Configurator** is aangekondigd: de tegel staat er al, maar is nog niet aan te klikken (verzoek van Peter)
- **Verbeterverzoeken** — Nieuw: de status **geparkeerd** voor een verzoek dat niet is afgewezen maar waar nu niet aan gewerkt wordt. Het staat niet meer bij Open, heeft een eigen filter, en de indiener krijgt een bericht in de bel (verzoek van Peter)
- **Verbeterverzoeken** — Verbeterd: achter het zoekvak (dat smaller is geworden) staan de **aantallen per status**; klik op een status om alleen die verzoeken te zien (verzoek van Peter)
- **Verlof** — Nieuw: een aanvraag die nog **niet beoordeeld** is kun je in de kalender met de muis **verschuiven**: pak de linkerrand voor het begin, de rechterrand voor het eind, of het midden voor de hele periode. Een kader laat zien waar hij komt; Esc breekt af. Wie beoordeelt krijgt een melding van de wijziging. Goedgekeurd verlof schuift niet (verzoek van Peter)
- **Verlof** — Verbeterd: in de kalender kun je **meer maanden naast elkaar** zetten (1, 2, 3, 6 of 12; je keuze blijft onthouden) en met het **muiswiel bladeren**: draai op de balk met de maand of op de regel met de dagen, of houd Shift ingedrukt in de kalender zelf. De pijlen gaan steeds één maand verder of terug (punt van Freek)
- **Hele app** — Verbeterd: bij het openen van een scherm staat de cursor meteen in het **zoekveld** (of anders het eerste invoerveld), zodat je direct kunt typen; bijvoorbeeld bij Broodjes. Niet op een aanraakscherm, daar zou het schermtoetsenbord openspringen (verzoek van Peter)

## 3-12-2026

- **Projecten** — Verbeterd: in het tabblad **Open bestellingen** staat bij elke regel met een MDE-artikel een **miniatuur**; houd de muis erop voor een grote foto, zoals in Bestellingen (verzoek van Peter)
- **Hele app** — Verbeterd: de schermen gebruiken nu altijd de **volledige breedte** van het venster; de grens van 1900 punten is weg, zodat er op een breed scherm (of uitgezoomd) rechts geen lege strook meer is (verzoek van Peter)
- **Werknemers** — Verbeterd: bij het openen van het scherm staat de cursor meteen in het zoekvak, zodat je direct kunt typen (verzoek van Peter)
- **Tools ▸ See Electrical** — Nieuw (proef): kies een projectbestand van SEE Electrical (`.sep`) of sleep het op het vlak; je krijgt een overzicht van de **componenten** (naam, locatie, functie, type, kabel, blad; te filteren op letter en te doorzoeken) en de **stuklijst** per type met aantallen. Er wordt niets bewaard en het bestand wordt niet gewijzigd. Op de server is de Access-driver van Microsoft nodig (verzoek van Peter)
- **Projecten** — Nieuw: tabblad **Open bestellingen** bij een project: alle bestelregels van het project (ook van de werkorders) die nog geheel of deels geleverd moeten worden, met leverancier, besteld, geleverd, nog open en de afgesproken leverdatum (rood als die voorbij is). Het aantal staat op het tabblad; een klik op de PO opent de bestelling (punt van Arie)
- **Projecten** — Nieuw: ook bij een **werkorder** staan de knoppen **📅 Planning** en **🗂 Activity board**; ze openen de planning en het board die aan die werkorder gekoppeld zijn, en zijn grijs als er niets gekoppeld is (verzoek van Peter)
- **Projecten** — Nieuw: naast Folder en Planning de knop **🗂 Activity board**: opent het board dat aan het project gekoppeld is, met het aantal open kaartjes op de knop. Zonder board is de knop grijs (verzoek van Peter)
- **Projecten** — Verbeterd: het zoekvak **Klant** onthoudt wat je de vorige keer invulde; open je Projecten opnieuw, dan staat dezelfde klant er weer. Met ✕ wis je het (verzoek van Peter)
- **Projecten** — Nieuw: rechts van de tabs twee knoppen. **📁 Folder** toont de inhoud van de projectmap (de map onder de map van de klant die met het projectnummer begint): je bladert door de mappen, een klik op een bestand opent of downloadt het, en 📋 Pad kopieert het pad om in de Verkenner te plakken; **📅 Planning** opent de planning die aan het project gekoppeld is. Is er geen map of geen planning, dan is de knop grijs en zegt het wolkje waarom (verzoek van Peter)
- **Relaties** — Verbeterd: bij het openen van het scherm staat de cursor meteen in het zoekvak, zodat je direct kunt typen (verzoek van Peter)
- **Projecten** — Nieuw: bij **Nieuw project** maakt de app de **projectmap met de standaard mapstructuur** aan, onder de map van de klant: een map "projectnummer omschrijving" met alle vaste mappen en het lege projectdocument (een kopie van `@New project`). Heeft de klant nog geen map, dan vraagt de app erom en bewaart hij hem bij de klant. Met het vinkje bij Projectmap zet je het voor één project uit. Bestaat de map al, dan gebeurt er niets; er wordt nooit iets overschreven (verzoek van Peter)
- **Relaties** — Nieuw: bij een klant (tab Opties, onder Is klant) het veld **Projectmap**: de map waar de projecten van die klant staan. Met **Kies…** blader je door de mappen op de projectenschijf en kies je de map; 📋 kopieert het pad om in de Verkenner te plakken, ✕ haalt de map weer weg bij de klant. Nodig: het script `RelatieProjectmap_MariaDB.sql` (verzoek van Peter)
- **Bestellingen** — Nieuw: bij een regel met een MDE-nummer staat tussen het nummer en het vergrootglas een **miniatuur** van het artikel; ga je er met de muis op staan, dan zie je de foto groot (verzoek van Peter)
- **Bestellingen ▸ Artikelen aanmaken** — Verbeterd: als alle artikelen zijn aangemaakt sluit het venster vanzelf; alleen bij een fout of opmerking blijft het staan. En in de groepenkiezer staat de cursor meteen in het naamvak als je met + een nieuwe groep maakt (verzoek van Peter)
- **Bestellingen** — Nieuw: knop **Artikelen aanmaken…** boven de regels. Er opent een venster met de regels die nog geen MDE-nummer hebben, elk met een vinkje, de artikelcode en omschrijving (aan te passen) en de artikelgroep. Met **↓ alle** zet je de groep van één regel in één keer bij alle regels. Aanmaken maakt de artikelen, zet de leverancier van de bestelling erbij met zijn artikelnummer en de prijs van de regel, en vult het MDE-nummer in op de bestelregel. Bestaat een code al, dan staat dat bij die regel en gaan de andere gewoon door. Nodig: het recht Artikelbeheer (verzoek van Peter)
- **Bestellingen** — Nieuw: vinkje **Klant en project tonen** onder de filters. Dan staat in de lijst onder elke bestelling de klant en het project waar hij voor besteld is (van de werkorder van de bestelling). De keuze wordt op je pc onthouden (verzoek van Edwin)
- **Artikelen ▸ stuklijst en Samenstellingen** — Verbeterd: een regel die uit Inventor komt (INV) kun je nu ook **wissen**. In de stuklijst van een artikel klik je twee keer (✕, dan "zeker?"); in Samenstellingen komt de gewone vraag, met de waarschuwing erbij. Let op: een nieuwe import uit Inventor zet de regel terug, tenzij het onderdeel daar uit de samenstelling is of genegeerd wordt (dummy). Het aantal van zo'n regel volgt nog steeds uit de import (verzoek van Peter)
- **Producten ▸ Opbouw** — Nieuw: de app onthoudt de stuklijst en laat zien **wat er sindsdien in veranderd is**, bijvoorbeeld door een nieuwe import uit Inventor. In het scherm Onderdelen per stap staat onder Verschillen bovenaan wat nieuw is, wat vervallen is en waar het aantal gewijzigd is, met de datum van de vorige stand; zo zie je het verschil tussen "nieuw na de import" en "nog niet verdeeld". Met **Gezien, vastleggen** wordt de stuklijst van nu de nieuwe stand. Naast de knop Onderdelen per stap staat "stuklijst gewijzigd" zolang je het nog niet gezien hebt. De eerste keer dat je het scherm opent wordt de stuklijst vanzelf vastgelegd. Nodig: het script `ProductOpbouwStuklijstStand_MariaDB.sql` (verzoek van Peter)
- **Producten ▸ Opbouw** — Nieuw: **verschillen met de stuklijst**. Naast de knop Onderdelen per stap zie je of de onderdelen in de stappen nog kloppen met de stuklijst van het artikel, bijvoorbeeld na een nieuwe import uit Inventor ("3 nog te verdelen · 1 te veel in de stappen · 2 niet in de stuklijst", of een vinkje als alles klopt). In het scherm zelf zet de knop **Verschillen** links de lijst met wat niet klopt: een onderdeel dat in geen stap staat of te weinig verdeeld is sleep je vanuit die lijst naar een stap; bij een onderdeel dat te veel of niet meer in de stuklijst staat zie je in welke stappen het staat, en een klik wijst het rechts aan. Wat niet meer in de stuklijst staat haal je met één knop uit alle stappen (verzoek van Peter)

## 2-12-2026

- **Producten ▸ Opbouw** — Nieuw: **Onderdelen per stap**, een groot scherm bij het producttype (knop **🧩 Onderdelen per stap…** op de tab Opbouw). Links staat de stuklijst van het artikel dat bij het type hoort, rechts de stappen van de opbouw. Je sleept een onderdeel naar de stap waar het wordt ingebouwd; wat verdeeld is verdwijnt links, zodat je ziet wat er nog over is. Een samenstelling sleep je als geheel of je klapt hem open en verdeelt de onderdelen los. In een stap versleep je de regels aan de greep ⠿ om de volgorde te veranderen, of naar een andere stap; met het aantal verdeel je een regel over meer stappen. Ook **gereedschap** en **hulpstukken** (poka-yoke) uit de artikeldatabase hang je zo aan een stap, en een onderdeel dat niet in de stuklijst staat kun je toevoegen. Ga je op een klein plaatje staan, dan zie je de artikelfoto groot. Bij het exemplaar staan ze onder de stap, om te lezen. Nodig: het script `ProductOpbouwOnderdelen_MariaDB.sql` (verzoek van Peter)
- **Producten ▸ Opbouw** — Nieuw: de 24 stappen van de mechanische opbouw van de MPR-1, uitgeschreven door Sjoerd, staan klaar als script `ProductOpbouw_MPR1_MechanischeOpbouw_MariaDB.sql`. Ze komen onder de fase Mechanisch opbouwen in drie subfases (Base, Joint 1, Joint 2 en spindel) en worden op volgorde afgewerkt (verzoek van Peter, stappen van Sjoerd)
- **Producten ▸ Opbouw** — Nieuw: **controlepunten** bij een stap. Bij het producttype leg je per stap vast wat de monteur meet of controleert (rechtermuisknop op de stap ▸ **Controlepunten…**): een getal met onder- en bovengrens en eenheid, ja/nee, een keuze uit een lijst of tekst, verplicht of niet, met een toelichting. Bij het exemplaar staan ze onder de stap; een verplicht punt dat leeg is, of een waarde die niet goed is (buiten de grenzen, "nee"), houdt het vinkje van de stap tegen. De waarde wordt wel bewaard en komt met naam en tijd in de historie. Nodig: het script `ProductOpbouwControlepunten_MariaDB.sql` (verzoek van Peter)
- **Producten ▸ Attributen** — Nieuw: een attribuut kan nu ook bij een **stap** van de opbouw horen in plaats van alleen bij een hoofdfase (kolom **Invullen in fase of stap**). Het staat dan bij het exemplaar onder die stap, en een verplicht attribuut moet ingevuld zijn voor de stap afgevinkt kan worden (verzoek van Peter)
- **Inventor-boom** — Verbeterd: de kolom **Onderdeel** is begrensd in breedte. Een lange omschrijving uit Inventor eindigt op "…" (de hele tekst staat in het wolkje), zodat Aantal, Artikel en de rest dichterbij staan en op het scherm passen (verzoek van Peter)
- **Test PCB** — Nieuw: het recept **Nulpositie instellen** van de Swivel laat na het instellen de posities van Joint 1 en 2 zien, elk met een **meter** (baan van −512 tot 512 met een wijzer en een streepje op nul), tot je op **Stop** drukt. Zo test je meteen of de nulpositie klopt. Stop telt hier als klaar: het recept is dan geslaagd. Nodig: het script `DriveRecepten_SwivelNulpositie2_MariaDB.sql` en werkplek-agent 1.28.0 (verzoek van Peter)
- **Controllertypen** — Nieuw: in een testrecept kan een stap `wacht` de optie `"tot_stop": true` krijgen (meekijken tot Stop, daarna gaat het recept verder), en een monitor-object met `min` en `max` krijgt in Test PCB ook een meter
- **Planning** — Opgelost: de **lineaal** stopte onderaan het scherm; hij loopt nu door tot de laatste regel, ook als je naar beneden schuift. De knop **📏 Lineaal** is paars zolang de lineaal aan staat (melding van Peter)
- **Verbeterverzoeken** — Verbeterd: een verzoek met de status **Bezig** heeft een lichtgroene achtergrond, zodat je in de lijst meteen ziet waar aan gewerkt wordt (verzoek van Peter)
- **PO's van klanten** — Verbeterd: de kolom **Klant** is smaller, zodat de kolom **Termijnen** (voorheen "Term.") rechts goed leesbaar is en de lijst eerder op het scherm past (verzoek van Peter)
- **Licenties** — Verbeterd: bij een nieuwe M-Pede-licentie staat naast het veld voor het serienummer van Joint3 een **infoteken**: wijs het aan of klik erop en je ziet waar het nummer in de PLC staat (`Robots[x].Status.Joint[3].Drive.Identity.SerialNumber`) (punt van Arnold)
- **Kerst** — Nieuw: **zoek de kerstman**. Elke dag zit er op een andere pagina van de app een klein kerstmannetje 🎅 dat uit de rand van het scherm piept. Zie je hem, klik hem dan aan: je komt op het lijstje van die dag. Rechtsboven staat hoe vaak hij vandaag al gevonden is; een klik daarop toont wie hem vond en de stand van de maand. De kerstmodus staat nu voor iedereen standaard aan; met het sneeuwvlokje ❄ zet je alles uit (idee van Peter)
- **Kerst** — Nieuw: tot en met 1 januari heeft de app een **kerstmuts** op het logo, valt er zachtjes **sneeuw** en hangt er een **slinger met lampjes** onder de bovenbalk; de lampjes knipperen even als je iets bewaart. Liever niet? Met het sneeuwvlokje ❄ rechtsboven zet je het uit (en weer aan); dat wordt per browser onthouden (idee van Peter)
- **Licenties** — Nieuw: de tegel **Padplanning** werkt. De License Manager van MPR PathPlanning zit nu in de app: klanten, projecten en machines met hun licentiestand, een aanvraag van de klant innemen, een volledige of proeflicentie ondertekenen, een licentiebestand opnieuw ophalen, een overzicht van alle machines (ook naar CSV), het logboek en het beheer van de sleutels. De sleutel staat op de server, zodat je bij het uitgeven geen wachtwoord hoeft te typen. De gegevens van het programma op de pc neem je een keer over; daarbij wordt elke licentie nagerekend (opzet van Arnold)
- **Test PCB** — Nieuw: een testrecept kan een **beknopt venster** krijgen met de instelling `{"stap": "kort"}`: alleen de uitleg, Start/Stop, de stappen met hun uitslag en het logboek ingeklapt. Bedoeld voor een recept dat één handeling doet, zoals de nulpositie van de Swivel vastleggen; het recept daarvoor staat klaar in een script (verzoek van Peter Verschuure)
- **Producten** — Verbeterd: het zoekvak zoekt nu ook in de **exemplaren**: op klant, project, werkorder en opmerking. Zoek je bijvoorbeeld op "Nomi", dan krijg je de types met een exemplaar bij Nomi en staan in de lijst alleen die exemplaren, met een knop om toch alles te tonen (verzoek van Tim)
- **Activity board** — Nieuw: met **Ctrl+Enter** bij het typen van een nieuw kaartje wordt het bewaard zonder de eigenschappen te openen en typ je meteen het volgende; Enter opent de eigenschappen zoals voorheen (verzoek van Tim)
- **Producten** — Verbeterd: een exemplaar (bv. een machine) hoort bij het **project van zijn werkorder**; dat project staat nu in de lijst, onder de velden op het tabblad Algemeen en bij elke werkorder in de keuzelijsten (verzoek van Peter)
- **Producten ▸ Samenstelling** — Verbeterd: hetzelfde product mag **meer keren** in de samenstelling van een producttype staan, elk op een eigen regel (plaats), bijvoorbeeld vijf robots van hetzelfde type in een machine; bij een exemplaar blijft een gekoppeld product op de regel staan waar je het koppelde. Wat "halffabricaat" heette, heet hier nu "product" (verzoek van Peter)

## 1-12-2026

- **Artikelen ▸ Inventor-boom** — Nieuw: een onderdeel dat geen artikel hoeft te zijn kun je **negeren (dummy)**. In het koppelscherm van een rode regel staat de knop **Negeren (dummy)…**; je kiest of het alleen onder die samenstelling geldt of overal, en kunt een reden opgeven. De regel is daarna grijs met een ovaal **dummy** en komt niet in de artikelsamenstelling; een genegeerde samenstelling neemt alles eronder mee. Het geldt ook voor volgende exports. **Herstellen**: klik op het ovaal. Eerst het script `InventorNegeer_MariaDB.sql` draaien (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: een **dubbelklik op een regel met een artikel** toont dat artikel met foto en gegevens, zoals een klik op het groene of oranje ovaal; een dubbelklik op een rode regel opent nog steeds het koppelscherm (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: het **commentaar** van de export staat ook in het keuzevak boven de boom, en de lijst met exports wordt opnieuw opgehaald als je hem opent, zodat een nieuwe export uit Inventor er meteen bij staat (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: het koppelscherm toont rechts het **plaatje** van het gekozen artikel (met het plaatje uit Inventor erboven) en de kolommen **Materiaal** en **Bewerkingen**; ook het formulier **Nieuw artikel** toont het plaatje en het materiaal uit Inventor (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Nieuw: bij **Nieuw artikel** zoekt de app in de **bestellingen** naar de code; van een eerdere bestelregel neem je met één klik de omschrijving, de leverancier, zijn artikelnummer en de prijs over (verzoek van Peter)

## 30-11-2026

- **Artikelen** — Opgelost: het tabblad **Alias** van een artikel was altijd leeg; het toont nu de aliassen, ook die uit de Inventor-boom, en je kunt er een alias **wissen** (melding en verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: de knop **Selecteer…** achter de gekozen export is weg; een klik op het vak zelf opent de keuze (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Nieuw: een rode regel zonder artikel heeft een **ovaal met een vraagteken**; een klik daarop of een **dubbelklik op de regel** opent één zoekscherm over **alle artikelen** (maak- en koopdelen) om te koppelen, met de knop **Nieuw artikel…** die het artikel aanmaakt en meteen koppelt; daarbij kun je optioneel een **leverancier, zijn artikelnummer en een prijs** opgeven en een nieuw merk toevoegen. Het rechtermuismenu en Negeren zijn vervallen (verzoek van Peter)
- **Gebouwbeheer ▸ Energie** — Nieuw: **piekstroom en spanning per fase**. Per dag de hoogste stroom op L1, L2 en L3 met het tijdstip, en de laagste en hoogste spanning, over de laatste 31 dagen; de hoogste stroom van de periode staat vet. Bij Nu staat ook de stroom per fase. De historie begint na het draaien van het script `Energie_Piekstroom_MariaDB.sql` (verzoek van Peter)
- **Gebouwbeheer ▸ Energie** — Verbeterd: gas staat overal met **drie decimalen**, zoals de meter het geeft (verzoek van Peter)
- **Gebouwbeheer ▸ Energie** — Opgelost: de melding "geen P1-telegram" bij de echte meter. De module geeft over http alleen een verwijspagina; de app leest nu over https en logt in zoals de webpagina van de module. De melding zegt voortaan ook wat er wel terugkwam (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Nieuw: **Artikeldatabase bijwerken** met een export uit Inventor. Elke samenstelling in de boom krijgt zijn directe onderdelen als artikelsamenstelling en het vinkje Samenstelling. Je ziet eerst per samenstelling wat erbij komt, weggaat of een ander aantal krijgt; pas na Bijwerken wordt er geschreven. Bij elke regel staat uit welke export hij komt, zodat een volgende import de veranderingen aanwijst. Regels die je met de hand toevoegt (kabels en dergelijke) blijven altijd staan. Regels zonder artikel houden de import tegen tot ze gekoppeld zijn of je ze overslaat. Alleen voor Artikelbeheer en Directie; eerst het script `ArtikelSamenstelling_InventorBron_MariaDB.sql` draaien (verzoek van Peter)
- **Artikelen ▸ Samenstelling** — Verbeterd: bij een regel uit Inventor (gemerkt met INV) zijn het aantal en het verwijderen niet meer met de hand te doen; dat volgt uit de import. De opmerking kun je wel aanpassen (verzoek van Peter)
- **Offertes** — Verbeterd: bij een offerte van **M-Pede Robotics B.V.** is het briefhoofd van de offerte en van het offertedocument een **rode balk** met het M-Pede-logo (M-PEDE wit, ROBOTICS zwart) en de afzender uit Relaties in wit. De andere BV's houden hun eigen briefhoofd (verzoek van Edwin)
- **Artikelen ▸ Inventor-boom** — Verbeterd: het **ArtikelID staat in een ovaal kader**, zoals in Collect Parts van de Inventor-add-in: **groen** als het onderdeel zelf een artikel is, **oranje** als het artikel bekend is via een alias. De kolommen isAssy, inInVault en VaultVersion zijn weg, net als het lapje "alias" (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: de export kies je niet meer uit een keuzelijst. De gekozen export staat op een regel met de knop **Selecteer…** erachter; die opent een venster waarin je kunt **zoeken** (nummer, samenstelling, bestand, commentaar), kunt **filteren op wie de export gemaakt heeft** en je **eigen exports kunt wissen** (na een vraag; de boom gaat mee) (verzoek van Peter)

## 29-11-2026

- **Bestellingen** — Verbeterd: de knop om het PO-nummer te kopiëren staat nu direct achter het nummer, vóór de naam van de leverancier (verzoek van Peter)
- **Bestellingen** — Verbeterd: de kolom MDE in de regels van een bestelling is breder, zodat het nummer niet meer onder het vergrootglas valt (verzoek van Peter)
- **Inventor-export** — Verbeterd: in de boom van een export staan de kolommen Volgnr, Parent, Level, CreatedAt, last_updated en ID niet meer; wat overblijft past beter op het scherm (verzoek van Peter)
- **Inventor-export** — Verbeterd: een regel zonder artikel is nu helemaal rood. Met de rechtermuisknop op zo'n regel kies je: koppelen aan een bestaand artikel, koppelen aan een nieuw artikel, of negeren. Koppelen aan een bestaand artikel werkt; de andere twee staan er al maar worden nog uitgewerkt. De knop Zoek artikel in de regel is daarmee vervallen (verzoek van Peter)
- **Inventor-export** — Nieuw: klik in de boom op een ArtikelID of op de artikelcode en je ziet het artikel in een venster, met foto en gegevens (verzoek van Peter)
- **Inventor-export** — Nieuw: in de boom staat op elke regel een klein plaatje van het onderdeel uit Inventor (uit te zetten met het vinkje Miniaturen). Sta je met de muis op zo'n plaatje, dan zie je het groot ernaast. Dat werkt voor exports die met de nieuwe Inventor-add-in gemaakt zijn; oudere exports hebben geen plaatjes (verzoek van Peter)

## 28-11-2026

- **Gebouwbeheer** — Nieuw: **Energie**. De app leest de slimme meter uit (stroom en gas, via de P1-module van Xemex) en bewaart elke vijf minuten de standen. Je ziet wat er nu verbruikt of teruggeleverd wordt, het verbruik van vandaag, en grafieken per dag, week, maand en jaar: afname boven de lijn, teruglevering eronder, gas apart. Met de tarieven (Directie vult ze in) staan de kosten erbij. Hiervoor moet Energie_MariaDB.sql gedraaid worden en het adres van de module in de instellingen staan (verzoek van Peter)
- **Werkplekken** — Verbeterd: op een werkplek (gedeelde pc) is het menu **Werknemers** nu te zien, met Verlof, Verjaardagen, Jubilea, Broodjes en Mijn pincode. Alleen "Werknemers bekijken/wijzigen" blijft daar dicht (verzoek van Peter)
- **Werknemers** — Nieuw: de tegel **Verlof** (Werknemers ▸ Verlof). Je vraagt vrije dagen aan (hele of halve dagen), ziet je aanvragen met de status en kunt ze intrekken. Een **kalender** per maand laat zien wie er weg is: groen is goedgekeurd, oranje gearceerd is in aanvraag. Wie het recht MagVerlofGoedkeuren heeft (of Directie) keurt goed of wijst af, ziet wie er tegelijk weg is en kan verlof voor een collega invoeren; de aanvrager krijgt een melding. Collega's zien alleen dat je weg bent, niet de soort of de toelichting. Doorgeven aan de loonadministratie volgt later. Hiervoor moet Verlof_MariaDB.sql gedraaid worden (verzoek van Peter)
- **Planning** — Nieuw: een **afhankelijkheid trekken**: ga op een balk staan, vlak erachter verschijnt een oranje pijltje; sleep dat naar een andere balk (verzoek van Freek)
- **Planning** — Nieuw: **soorten verbergen**: klik in de legenda onder de planning op een soort (bijvoorbeeld Done) en die balken of symbolen zijn uit beeld; nog een klik en ze zijn terug (verzoek van Freek)
- **Planning** — Nieuw: **📏 Lineaal**: een verticale lijn die je naar een dag sleept, om balken langs te leggen (verzoek van Freek)
- **Planning** — Nieuw: **kopie door slepen**: houd Alt ingedrukt terwijl je een balk versleept (of Ctrl bij het loslaten) en er komt een kopie op de nieuwe plek; werkt ook met meer geselecteerde balken (verzoek van Freek)
- **Planning** — Verbeterd: een klik op de naam van een groep klapt hem open of dicht (dubbelklik blijft wijzigen); **+ Balk** en **+ Symbool** in het rechtermuismenu komen op de dag waar je klikte (verzoek van Freek)
- **Algemeen** — Verbeterd: **Esc** sluit een open rechtermuismenu, in de hele app (verzoek van Freek)
- **Planning** — Opgelost: sleep je een balk naar een andere rij, dan blijft hij onderweg zichtbaar (hij verdween zodra hij zijn eigen rij verliet) (melding van Peter)
- **Planning** — Nieuw: **selectievenster**: sleep over een leeg stuk van de tijdbalk. Van links naar rechts selecteert de balken die er helemaal in vallen; van rechts naar links (gestippeld, groen) alles wat het venster raakt. Met Ctrl erbij komt het bij de selectie (verzoek van Peter)
- **Planning** — Nieuw: **opnieuw doen** met Ctrl+Y (of Ctrl+Shift+Z, of de knop ↷): wat je met Ctrl+Z ongedaan hebt gemaakt komt weer terug, tot je iets nieuws wijzigt (verzoek van Peter)
- **Planning** — Verbeterd: de rij waar de muis op staat **licht op** over de hele breedte, zodat je ziet bij welke naam een balk hoort (verzoek van Peter)
- **Planning** — Nieuw: **meerdere balken selecteren** met Ctrl+klik (of rechtermuisknop ▸ Selecteren). Versleep je er één, dan schuiven ze allemaal mee in de tijd. **Kopiëren en plakken**: Ctrl+C kopieert wat geselecteerd is, Ctrl+V plakt op de rij en de dag waar de muis staat; het kan ook met de rechtermuisknop (Kopiëren op een balk, Plakken in de tijdbalk). Esc heft de selectie op, Ctrl+Z maakt het ongedaan (verzoek van Peter)
- **Planning** — Verbeterd: tijdens het verslepen, verlengen of inkorten van een balk staan de **begindag en de einddag** ernaast, zodat je ziet waar hij terechtkomt (verzoek van Peter)
- **Planning** — Nieuw: **afhankelijkheden** tussen balken, zoals in Tom's Planner. Rechtermuisknop op een balk of symbool ▸ **Afhankelijkheid toevoegen…**, daarna klik je op de andere balk; er komt een oranje lijn met pijltjes naar rechts, van de vroegste balk naar de latere (klik je een eerdere balk aan, dan wisselen de twee om). In hetzelfde menu haal je een afhankelijkheid weer weg. Het is een tekening: balken verschuiven er niet door. Hiervoor moet Planbord_MariaDB.sql opnieuw gedraaid worden
- **Planning** — Nieuw: **commentaar** op een moment. Rechtermuisknop op de plek in de tijdbalk ▸ **+ Commentaar op …**; er komt een 💬 op die dag en de tekst staat in het wolkje als je eroverheen gaat
- **Planning** — Nieuw: knop **Alles open** naast Alles dicht. Kies je een groep in het filter, dan klapt die groep meteen helemaal open, ook wat eronder hangt. En met het **muiswiel in de tijdsbalk** (de kop met maanden en weken) verander je de schaal: omhoog voor minder weken, omlaag voor meer; de week onder de muis blijft op zijn plek
- **Gebouwbeheer** — Nieuw: in het venster **🗓 Schema…** van een Tado-ruimte staat onderaan de **afwezig-temperatuur** (wat de ruimte aanhoudt als er niemand is). Met het recht Directie of Netwerk wijzig je hem en sla je hem op (verzoek van Peter)
- **Gebouwbeheer** — Nieuw: knop **🗓 Schema…** per ruimte op het scherm Verwarming ▸ Tado. Je ziet het weekschema van de ruimte; met het recht Directie of Netwerk wijzig je de blokken (begintijd, aan of uit, temperatuur), voeg je blokken toe of haal je ze weg, en sla je per dagsoort op (verzoek van Peter)
- **Gebouwbeheer** — Nieuw: op het scherm **Verwarming ▸ Tado** stel je per ruimte de temperatuur in met **−** en **+** en de knop Instellen. De waarde geldt tot het volgende blok van het weekschema; met **Terug naar schema** haal je hem eerder weg (verzoek van Peter)

## 27-11-2026

- **Gebouwbeheer** — Nieuw: scherm **Verwarming ▸ Tado**. Per ruimte de temperatuur, de ingestelde waarde, de vochtigheid, hoe hard de verwarming gevraagd wordt en of er een raam open staat. Koppelen gaat één keer met een code die je zelf bij Tado goedkeurt (Directie of Netwerk); het wachtwoord van Tado komt niet in de app. Voorlopig alleen kijken, instellen kan nog niet (verzoek van Peter)
- **Artikelen** — Opgelost: zoeken op een artikelnummer vond een samenstelling of maakdeel alleen met een **#** ervoor. Typ je alleen het nummer, dan komt dat artikel nu altijd mee, ook als het vinkje Maakdelen anders staat (melding van Sjoerd)
- **Bestellingen** — Nieuw: knop **📎 Bijlagen (ZIP)…** boven de regels. Je ziet de bijlagen van alle regels van de bestelling, vinkt aan wat mee moet (alles, niets of per soort bestand) en downloadt ze als één ZIP-bestand; een los bestand downloaden kan ook (verzoek van Freek)
- **Gebouwbeheer** — Nieuw: onderdeel **Verwarming** met een tegel **Tado**. De tegel staat er als plek; het scherm erachter komt nog (verzoek van Peter)
- **Offertedocument** — Nieuw: een prijstabel van **een keuze van delen**. Kies bij Deel voor *Een keuze van delen…* en vink de delen uit de calculatie aan; elk deel wordt een regel en het totaal is hun som (verzoek van Peter)
- **Offertedocument** — Verbeterd: een prijstabel van één deel uit de calculatie zonder delen eronder toonde alleen de vette totaalregel. Nu staat het deel zelf als regel boven de streep, met eronder **Totaal exclusief btw** (verzoek van Peter)
- **Calculaties** — Nieuw: **meer regels kiezen** met Ctrl+klik (erbij of eraf) of Shift+klik (alles ertussen), en regels **kopiëren en plakken**: Ctrl+C en Ctrl+V, de knoppen Kopiëren en Plakken in de werkbalk, of de rechtermuisknop. Plakken zet de regels onder de regel waar je staat of in de gekozen groep, ook in een andere calculatie. Met meer regels gekozen kun je ze ook in één keer verwijderen (verzoek van Edwin)
- **Berichten (bel)** — Nieuw: in de bel kies je bij het filter **Verzonden** en zie je de berichten die je zelf aan collega's stuurde: aan wie, wanneer, en of het al gelezen is. Na het draaien van een klein script blijven ze ook staan als de ontvanger ze wist (verzoek van Peter)
- **Offertes** — Nieuw: knop **🧾 Factuur maken…** bij een offerte. Het factuurvenster opent met de BV, klant, het project, de omschrijving (met het offertenummer) en de bedragen van de offerte al ingevuld; je past aan wat nodig is en slaat op. Voor wie mag factureren (Financial of Directie) (verzoek van Edwin)

## 26-11-2026

- **Activity board** — Verbeterd: het blok **Open activiteiten van** staat standaard ingeklapt; je ziet alleen de regel met de naam, het aantal en hoeveel er te laat zijn. Zet je het open met Tonen, dan blijft het op die pc open (verzoek van Arnold)
- **Artikelen zoeken** — Verbeterd: losse tekens in de zoektekst (zoals het streepje in "DIN 912 - M8x45") tellen niet meer als zoekwoord; alleen woorden van twee tekens of meer. Geldt overal waar je artikelen zoekt (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Nieuw: bij een rode regel (geen artikel) staat **🔍 Zoek artikel**. Kies het artikel en de naam van het part komt als **alias** bij dat artikel; de regel is daarna gekoppeld (met het lapje "alias"), net als alle andere regels met die naam, ook in volgende exports. Voor wie artikelen mag bewerken (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: de keuzelijst toont nu de **exports uit de nieuwe hoofdtabel** (nummer, samenstelling, wie, wanneer, aantal regels); elke export blijft bewaard. Onder de keuze staan het commentaar, de bestandsnaam, de computer en de versie van de add-in (verzoek van Peter)
- **Activity board** — Nieuw: op het startscherm staat bovenaan **Open activiteiten van** jou: alles wat op jouw naam staat en nog niet klaar is, over alle boards heen, met board, status, prioriteit en vervaldatum (te laat in rood). Een klik opent het board met die activiteit. Je kunt ook een collega kiezen (verzoek van Gerard)
- **Orderbatch** — Nieuw: de **werkorder van een regel** is te wijzigen: klik op de werkorder in de lijst en kies een andere (alleen werkorders waarop ingekocht mag worden) (verzoek van Stein)
- **Planning** — Nieuw: de planning **onthoudt je filters**: het groepfilter, het filter per persoon, het aantal weken in beeld en "ook wat voorbij is". Per account, op de pc en in de browser waar je ze instelde (verzoek van Peter)
- **Planning** — Nieuw: in de kop met maanden, weken en dagen kun je met de muis naar links of rechts **slepen** om door de tijd te schuiven; de planning loopt per week mee (verzoek van Peter)
- **Planning** — Opgelost: bij 4 of 8 weken in beeld viel vandaag (de rode lijn) buiten beeld; nu staat vandaag er altijd in na Vandaag of na het kiezen van minder weken. Verbeterd: de rasterlijnen zijn duidelijker, en naast de filters staat **✕ Filter** om het groep- en persoonsfilter in één klik uit te zetten (verzoek van Peter)
- **Planning** — Verbeterd: het zoekvak, de filters en de knoppen staan links bij de rest in plaats van helemaal rechts op een breed scherm (verzoek van Peter)
- **Planning** — Nieuw: in het rechtermuismenu van een rij staat **Filter op groep** (vult het groepfilter in en vouwt alles in die groep uit), **Filter op wie** voor de namen op die rij, en **Filter wissen** (verzoek van Peter)
- **Planning** — Nieuw: onder de weeknummers staan de **dagen**, zodra er per dag genoeg ruimte is; het weekend is grijs en vandaag rood. De rijen krijgen dan ook een **raster per dag**. Kies **4 weken** of **8 weken** (nieuw in de keuzelijst) om ze op elk scherm te zien; op een breed scherm ook bij 13 weken of een half jaar (verzoek van Peter)
- **Menu** — Verbeterd: het menu **Productie** is weg. **EtherCAT IO** staat tijdelijk onder Beheer, in de groep Test (verzoek van Peter)
- **Planning** — Verbeterd: op een breed scherm gebruikt de planning nu de hele breedte (verzoek van Peter)

## 25-11-2026

- **Welkomstscherm** — Verbeterd: heeft de gastheer geen foto, dan staat er geen rondje met initialen meer; alleen de naam (verzoek van Peter)
- **Welkomstscherm** — Nieuw: per welkom kies je de **taal op het scherm** in de hal: Nederlands (standaard: "Welkom", "Uw gastheer") of Engels ("Welcome", "Your host") (verzoek van Peter)
- **Artikelen ▸ Inventor-boom** — Verbeterd: de lijst toont nu alle velden uit de tabel (Partnumber, Description, Material, ArtikelID, isAssy, inInVault, VaultVersion, volgnummer, parent, level, datums en ID); de tabel schuift opzij (verzoek van Peter)
- **Artikelen** — Nieuw: tegel **Inventor-boom** (Artikelen ▸ Inventor-boom): de samenstelling die uit Inventor is geëxporteerd als boom, met aantal, artikel, materiaal en Vault-versie. Regels zonder artikel staan rood. Alleen om te bekijken; artikelsamenstellingen ervan maken komt later (verzoek van Peter)
- **Planning** — Nieuw: in de kolom **Wie** staat een naam **oranje** als het geen werknemer in dienst is (inleners tellen als werknemer): Werkplaats, een vacature, een leverancier of iemand die uit dienst is (verzoek van Peter)
- **Planning** — Verbeterd: **dubbelklik** op een rij (naam of Wie) opent Wijzigen; open- en dichtvouwen gaat alleen nog met het pijltje. In het rechtermuismenu van een groep staan **Alles uitvouwen** en **Alles inklappen** (die groep met alles eronder) (verzoek van Peter)
- **Projecten** — Nieuw (probeersel): een tab **Planning** bij een project waar een groep uit de Planning aan gekoppeld is. Daarin de **mijlpalen** met de datum en hoe lang het nog duurt, en de **taken die nu lopen** met wie, tot wanneer en hoe lang nog. De naam van een rij opent hem in de planning (verzoek van Peter)
- **Bestellingen** — Verbeterd: het vinkje **Geannuleerde tonen** staat op een eigen regel onder de knoppen, links (verzoek van Peter)
- **Planning** — Nieuw: een **groepfilter** naast het zoekvak: kies een groep en je ziet alleen die groep, meteen opengeklapt (ook een groep die al voorbij is). Te combineren met het filter per persoon en met zoeken (verzoek van Peter)
- **Planning** — Verbeterd: de kleur van een rij is weer een zachte tint met een gekleurde streep links (de volle kleur was te fel); nog steeds alleen achter Activiteit en Wie (verzoek van Peter)
- **Planning** — Nieuw: **Ctrl+Z** (of de knop ↶) maakt je laatste wijziging ongedaan: een balk verslepen, langer of korter maken, wijzigen of verwijderen, een rij toevoegen, wijzigen, verplaatsen of verwijderen (met alles eronder), een kleur en een koppeling. Tot dertig stappen terug, alleen je eigen wijzigingen in het scherm dat open staat. In het rechtermuismenu staat een streep onder de +-keuzes (verzoek van Peter)
- **Planning** — Verbeterd: bij het koppelen aan een project vind je projecten nu ook op de **naam van de klant** (typ "weyers" en je krijgt de projecten van Weyers) (verzoek van Peter)
- **Planning** — Nieuw: het blok **Planning** met een link naar de gekoppelde groep staat nu ook bij een **werkorder** (in Projecten) en bij een **klant** (in Relaties; daar ook de groepen van projecten en werkorders van die klant). Kom je via zo'n link in de planning en staat er van die groep niets in beeld, dan schuift de tijdbalk mee naar de eerste balk die nog loopt of komt (verzoek van Peter)
- **Artikelen ▸ In orderbatch** — Verbeterd: de werkorder staat op de **laatst gebruikte van je eigen account**; is die er nog niet, dan blijft het veld leeg en kies je zelf. Voorheen stond er altijd de standaard-voorraadorder (verzoek van Stein)
- **Planning** — Nieuw: **overzicht per persoon**. Kies naast het zoekvak een naam en je ziet alleen wat er voor die persoon gepland staat, met de groepen erboven. De lijst bevat de gekoppelde werknemers en de namen die nog als tekst bij Wie staan (verzoek van Peter)
- **Projecten** — Nieuw: is een groep in de **Planning** aan het project (of een werkorder ervan) gekoppeld, dan staat er rechts een blok **Planning** met een link; die opent de planning op die groep (verzoek van Peter)
- **Planning** — Verbeterd: een dichtgeklapte groep toont een volle donkergrijze balk in plaats van een arcering (verzoek van Peter)
- **Activity board** — Verbeterd: het oranje kader om je eigen kaarten is dunner (3 in plaats van 6 pixels) (verzoek van Peter)
- **Planning** — Verbeterd: de knoppen **Namen koppelen…** en **Tom's Planner overzetten…** zijn weg (overzetten kan alleen nog zolang de planning leeg is). Werknemers koppel je per rij via Wijzigen… (verzoek van Peter)
- **Planning** — Nieuw: een **schuifbalk** onder de tijdbalk om door de tijd te schuiven, van de eerste tot de laatste balk in de planning; hij staat altijd in beeld (verzoek van Peter)
- **Planning** — Verbeterd: alleen de rijen schuiven nog; de knoppen, de maanden en weken en de legenda blijven in beeld (verzoek van Peter)
- **Planning** — Verbeterd: de kleuren staan meteen in het rechtermuismenu van een rij; je hoeft niet meer eerst op Kleur te klikken (verzoek van Peter)
- **Planning** — Verbeterd: de kleur van een rij is nu de volle kleur (was een lichte tint) en staat alleen achter Activiteit en Wie, niet meer op de tijdbalk (verzoek van Peter)
- **Planning** — Nieuw: een rij kan een **kleur** krijgen (tien kleuren): rechtermuisknop ▸ **Kleur**, of in het venster **Wijzigen…** (heette "Naam en wie wijzigen…"). De rij krijgt een gekleurde streep en een zachte tint (verzoek van Peter)
- **Wiki** — Verbeterd: de uitlegtekst onder de ruimtes (rechtermuisknop en slepen) is weg (verzoek van Peter)
- **Menu** — Verbeterd: **Planning** staat nu direct onder Activity board, en het logo staat in het midden van de zijbalk (verzoek van Peter)
- **Planning** — Nieuw: **Wie** is nu te koppelen aan **werknemers**. In het venster van een rij (rechtermuisknop ▸ Naam en wie wijzigen) kies je een of meer werknemers; wie geen werknemer is (Werkplaats, een vacature, een leverancier) typ je in het vak eronder. Met de knop **Namen koppelen…** zet je de namen uit Tom's Planner in één keer om: per naam staat de werknemer al ingevuld waar dat duidelijk is, de rest kies je zelf of laat je als tekst staan. In de kolom Wie staat de voornaam (met de eerste letter van de achternaam als er meer collega's zo heten) (verzoek van Peter)
- **Planning** — Nieuw: een groep (of een losse rij) is te **koppelen aan een project, een werkorder of een klant**, net als een Activity board. Rechtermuisknop op de rij ▸ **Koppelen aan klant, project of werkorder…**, kies de soort, zoek en klik. Het nummer (of de klantnaam) staat daarna klein achter de naam; bij een project of werkorder is dat een link naar het project. In hetzelfde venster kun je de koppeling wijzigen of weghalen. Koppelen mag wie de planning mag bewerken (verzoek van Peter)
- **Planning** — Nieuw: de planning is nu ook te **bewerken**, voor wie het nieuwe recht **Planner** heeft (Werknemers ▸ Rechten) en voor de Directie; kijken mag iedereen. Een balk versleep je naar een andere datum of een andere rij, en aan de rand trek je hem langer of korter. Dubbelklik op de tijdbalk maakt een nieuwe balk; een klik op een balk opent hem om de soort, de datums en de tekst te wijzigen of hem weg te halen. Met de rechtermuisknop op een rij voeg je een balk, een symbool of een rij toe, wijzig je naam en wie, of verwijder je de rij. Een rij versleep je in de boom naar een andere groep of een andere plek. Met **+ Groep** begin je een nieuwe groep. Wat een collega wijzigt, zie je meteen (verzoek van Peter).
- **Planning** — Nieuw: een eigen menu **Planning**, dat Tom's Planner gaat vervangen. De planning uit Tom's Planner is over te zetten en staat er dan net zo in: groepen met daaronder activiteiten, en rechts de tijdbalk met de balken (Done, To Do, Periode, Out of office, Vertraging) en de symbolen (mijlpaal, levering, wachten op de klant). Je klapt groepen open en dicht, bladert door de tijd, kiest hoeveel weken je ziet en zoekt op activiteit of persoon. Dit is de eerste stap: bekijken. Bewerken en een groep koppelen aan een klant, project of werkorder volgen. De oude Projectplanning onder Projecten is uit het menu (verzoek van Peter).
- **Licenties** — Verbeterd: de knop om het oude bestand `licenses_issued.csv` over te nemen is weg; de lijst staat in de app (verzoek van Peter).
- **Licenties** — Verbeterd: het serienummer voor de licentie heet op het scherm nu overal **Joint3 (Drive B)** in plaats van "4e drive" (verzoek van Peter).
- **Wiki** — Verbeterd: een artikel zonder tekst toont geen leeg vak meer, en hangt er precies één HTML-bestand aan, dan staat dat meteen in beeld (zonder eerst op Bekijken te klikken). Zo kan een artikel gewoon een HTML-pagina zijn (verzoek van Peter).
- **Wiki** — Nieuw: de **volgorde van ruimtes** verander je door een ruimte tússen twee andere te slepen; er verschijnt een streep waar hij komt. Op een ruimte laten vallen hangt hem er nog steeds onder (verzoek van Peter).
- **Hele app** — Verbeterd: het icoontje van een wachtwoordbeheerder (1Password en dergelijke) verschijnt niet meer in gewone tekstvakken, zoals de naam van een ruimte in de wiki. Bij een echt wachtwoordveld blijft het wel (melding van Peter).
- **Wiki** — Nieuw: een ruimte krijgt een **getekend icoon** naar keuze (bijvoorbeeld een printplaat voor Elektronica): rechtermuisknop ▸ Naam, icoon en omschrijving, en kies er een of zoek op "printplaat", "tandwiel" enzovoort. Een **lege ruimte wis je** met rechtermuisknop ▸ Wissen. En een **ruimte versleep je** naar een andere ruimte om hem daaronder te hangen, of naar de lege plek onder de boom om hem bovenaan te zetten (verzoek van Peter).
- **Wiki** — Nieuw: een artikel verplaats je door de regel te **slepen** naar een andere ruimte: op een ruimte in de zijbalk of op een tegel van een subruimte (verzoek van Peter).
- **Wiki en Licenties** — Verbeterd: bij een nieuwe ruimte, een nieuw artikel en een nieuwe licentie staat de cursor meteen in het eerste veld, zodat je direct kunt typen (verzoek van Peter).
- **Wiki** — Verbeterd: de lijst met versies staat nu achter de knop **🕘 Versies** boven het artikel, zodat het artikel de hele breedte krijgt. De knop toont het aantal; een klik klapt de lijst open, waar je een oude versie bekijkt of terugzet (verzoek van Peter).
- **Licenties** — Verbeterd: een nieuwe licentie maak je met de knop **+ Nieuwe licentie**, in een venster. Je kiest het product (bijvoorbeeld MPR-1) en het serienummer van de robot; typen, of de **QR-code op de robot fotograferen met je telefoon**. De app zoekt de robot op in Producten en neemt het serienummer van de vierde drive in de EtherCAT-keten zelf over. Klik in de lijst op een regel en de gegevens met de code staan links, zoals in het programma van Gerard. Vervallen heet nu **Wissen**. Met het **zoekvak** boven de lijst vind je de licentie van een robot terug: typ het robotnummer en de gegevens staan meteen links (verzoek van Peter).
- **Wiki** — Nieuw: een bijlage bij een artikel wis je met de **rechtermuisknop** op de bijlage (Wissen…), na een vraag om bevestiging. Het bestand gaat dan echt weg; staat er in de tekst nog een verwijzing naar, dan zegt de vraag dat erbij (verzoek van Peter).
- **Licenties** — Nieuw: onder Tools staat **Licenties**, met een tegel per product. Als eerste **M-Pede Robotics**: vul het serienummer van de J3-drive, het robotnummer en een notitie in en je krijgt de licentiecode met de regel voor de PLC om te kopiëren. Alle uitgegeven codes staan in een lijst in de app (niet meer in een los bestand), met wie hem maakte; de bestaande lijst neem je met één knop over. De tegel Padplanning staat er al en volgt later. Voor wie het nieuwe recht **Licenties** heeft (Werknemers ▸ Rechten) en voor de Directie (verzoek van Peter, uit het programma van Gerard).
- **Wie is er in de app** — Opgelost: een scherm dat al gesloten was, kon zich daarna nog aanmelden en bleef dan in de lijst staan. Dat kan niet meer (melding van Peter: vijftien keer "wiki").
- **Wiki** — Verbeterd: ruimtes toevoegen en wijzigen doe je nu met de **rechtermuisknop** op de plek zelf. Op een ruimte in de zijbalk of op een tegel: subruimte eronder, ruimte ernaast, nieuw artikel, of naam wijzigen. Op de lege plek onder de boom: een nieuwe ruimte. De losse knoppen daarvoor zijn weg (verzoek van Peter).
- **Wiki** — Nieuw: ruimtes kunnen onder elkaar hangen, tot acht lagen diep (bijvoorbeeld Software ▸ PLC ▸ Omron ▸ Motion). In de zijbalk klap je een ruimte open met het pijltje; in een ruimte staan de subruimtes als tegels bovenaan. Met **+ Subruimte** en **+ Ruimte** voeg je ze zelf toe, met **Naam…** wijzig je naam, icoon en omschrijving (verzoek van Peter).
- **Wiki** — Nieuw: een HTML-bestand dat als bijlage bij een artikel staat, bekijk je met de knop **Bekijken** direct onder het artikel, of groot in een nieuw tabblad. Het bestand draait afgeschermd: het werkt zoals bedoeld, maar kan niet bij de app (verzoek van Peter).
- **Wiki** — Verbeterd: de Wiki staat nu helemaal onderaan in het menu (verzoek van Peter).
- **Wiki** — Nieuw: in het menu staat **Wiki**, de kennisbank van MDE. Per ruimte (MDE Automation, Projecten, Mechanica, Software, Elektro, Werkplaats, Financieel, Management) schrijf je artikelen met kopjes, lijsten, tabellen, plaatjes en bijlagen. Elke keer opslaan maakt een versie; een oude versie is terug te zetten en er verdwijnt nooit iets. Je zoekt in alle artikelen tegelijk, verwijst naar een ander artikel met `[[Titel]]` en kunt een artikel aan een project hangen. Dit is de eerste stap; medewerkerpagina's met competenties en het projectproces volgen (opzet van Freek).
- **Backups (NAS)** — Nieuw: de Synology NAS meldt zelf aan de app hoe elke backup van Hyper Backup afliep. Mislukt een backup, of komt er te lang geen bericht "gelukt", dan krijgt de Directie een melding in de bel 💾. Onder Beheer ▸ Systeem ▸ **Backups (NAS)** staat per taak de stand, wanneer hij voor het laatst lukte, en alle berichten van de NAS (verzoek van de Directie).

## 24-11-2026

- **Verbeterverzoeken** — Nieuw: bij het invoeren van een idee (het lampje 💡 en *+ Nieuw verzoek*) kies je meteen de **prioriteit**: hoog, gemiddeld of laag. Kiezen hoeft niet; zonder keuze blijft hij leeg en zet Directie hem later (verzoek van Peter).
- **Activity board** — Verbeterd: klik je bij *Board openen of maken* op een project, werkorder of klant waar nog geen board voor is, dan vraagt de app eerst "Nieuw board maken?". Voorheen stond er na één (verkeerde) klik meteen een board. Een regel met het labeltje **board** opent zoals altijd direct (punt van Gerard).
- **Claude Shares** — Nieuw: onder Tools staat **Claude Shares**. Kies een project en sleep er een .md- of .txt-bestand uit Claude bij (bijvoorbeeld hoe de PLC-, HMI- of Aurora-software is opgebouwd); een collega leest het in de app, kopieert de tekst naar Claude en gaat ermee verder. Elk document heeft een naam en **versies**: sleep je een nieuwer bestand op het document, dan wordt dat de geldende versie en gaat de vorige naar het archief; een oude versie is terug te zetten. Voor wie het nieuwe recht **Engineering** heeft (Werknemers ▸ Rechten) en voor de Directie (verzoek van Arnold).
- **Activity board** — Opgelost: een afbeelding slepen of plakken gaf de melding "Afbeelding toevoegen is niet gelukt ... foreign key constraint fails"; de app wist bij het bewaren niet wie je was (melding van Arnold).
- **Verbeterverzoeken** — Nieuw: een verzoek kan een **prioriteit** krijgen (hoog, gemiddeld, laag); Directie kiest hem in een eigen kolom vóór de status, de rest ziet daar een chipje. Bovenaan de lijst staat een filter Prioriteit (verzoek van Peter).
- **Activity board** — Nieuw: een plaatje bij een activiteit **plakken met Ctrl+V** (bijvoorbeeld een schermafdruk). Staat de cursor in een tekstveld of klik je op het vakje ernaast, dan komt het bij dat veld; anders vraagt de app onder welk veld (verzoek van Peter).
- **Activity board** — Opgelost: in een statuslijst viel de keuzelijst van een vakje weg onder de rand van de tabel, zodat je alleen "todo" zag; hij opent nu bij de muis en toont alle vier de statussen (melding van Peter).
- **Activity board** — Nieuw: **statuslijsten**. Op elk board staat een tabblad ▦ Statuslijsten (of klik ▦ + Statuslijst naast + Activiteit). Een statuslijst is een tabel om bijvoorbeeld acht machines na te lopen: de machines als kolommen, de punten als rijen onder kopjes, en per vakje een status (todo, bezig, testen, klaar). Wijs een vakje aan om te zien wie de status zette en wanneer; per rij kun je een opmerking zetten (idee van Arnold).
- **Activity board** — Verbeterd: in de pop-up van een kaartje licht de gekozen **prioriteit** op in dezelfde kleur als op het kaartje (Hoog rood, Gemiddeld geel); de andere knoppen blijven zoals ze waren (punt van Arnold).
- **Algemeen** — Verbeterd: in de donkere modus staat nu het MDE-logo uit de huisstijl, met een dunne witte rand om de zwarte letters; op de telefoon staat het niet meer op een wit vlakje (punt van Arnold).
- **Activity board** — Nieuw: **afbeeldingen bij een activiteit**. Sleep een afbeelding op een tekstveld van de open activiteit (Samenvatting, Details, …) en hij staat rechts naast dat veld in een lijstje. Klik op de titel om hem groot te zien, met ‹ › om te bladeren; dubbelklik om titel en commentaar te wijzigen. Sleep je een afbeelding op een kaartje op het bord, dan vraagt de app eerst onder welk veld hij moet komen. Op het kaartje staat hoeveel afbeeldingen erbij horen (punt van Arnold).
- **Activity board** — Opgelost: punten in de afvinklijst naar boven of beneden **slepen** deed niets; dat werkt nu, met een streepje op de plek waar het punt komt. Alt+pijl omhoog/omlaag werkte al (melding van Arnold).
- **Activity board** — Nieuw: in de pop-up van een kaartje staat bij Toegewezen aan een snelknop **+ Ik**: één klik en de activiteit staat op jouw naam (punt van Arnold).
- **Uren** — Verbeterd: een regel verwijderen vraagt niet meer "Weet je het zeker?". De regel is meteen weg, en met **Ctrl+Z** (of de knop Ongedaan maken in de melding) zet je hem terug (verzoek van Peter).

## 23-11-2026

- **Bestellingen** — Nieuw: typ je een **artikelcode** in een bestelregel, dan kijkt de app of dat artikel in de artikelen staat (MDE-nummer, MDE-code, fabrikantcode of bestelnummer bij een leverancier). Eén treffer: omschrijving, MDE-nummer en prijs worden ingevuld. Meer treffers, of alleen het begin van een code getypt (FN3258): je krijgt een lijst om uit te kiezen. Geen treffer: de code blijft gewoon staan (verzoek van Peter).
- **Bestellingen** — Verbeterd: onder de regels van een bestelling staat altijd een **lege regel klaar**, zoals bij uren; je typt meteen door zonder eerst op + Regel te klikken. De regel wordt pas bewaard als je er iets in invult (verzoek van Peter).
- **Activity board** — Nieuw: een kaartje dat een ander kaartje **blokkeert**, krijgt vanzelf minstens de prioriteit van dat kaartje zolang het niet klaar is. Op het kaartje staat dan bijvoorbeeld "Hoog ↑" (de eigen prioriteit blijft bewaard), en **Op prioriteit** sorteert daarop (punt van Kees).
- **Activity board** — Verbeterd: in de pop-up van een kaartje heet Initiator nu **Aangemaakt**, met de naam en de datum achter elkaar; **Aangepast** staat er direct onder, ook met naam en datum op één regel (verzoek van Peter).
- **Activity board** — Nieuw: in de pop-up van een kaartje staat **Aangepast op** en **Aangepast door**: wanneer en door wie het kaartje het laatst is gewijzigd (punt van Kees).
- **Uitgaande facturen** — Nieuw: bij ＋ Uren en materiaal kun je met een vinkje ook het **materiaal van de werkorder** tonen: wat uit de voorraad is uitgegeven en wat op de werkorder is ingekocht. Je vinkt per regel aan wat op de factuur komt; de prijs is de verkoopprijs van het artikel, of je vult hem zelf in als die er niet is. Handig bij een storingsorder met uren en materiaal (verzoek van Edwin).
- **Publiceren** — Opgelost: de tien waarschuwingen over de PLC-koppeling bij het publiceren zijn weg. Aan de werking van Gebouwbeheer is niets veranderd (melding van Peter).
- **Netwerk** — Verbeterd: het netwerkscherm staat nu ook onder **Tools ▸ Netwerk**, voor wie het recht Netwerk heeft. Het menu Beheer is alleen voor de Directie, dus wie alleen het recht Netwerk had kon er niet via het menu bij (vraag van Peter).
- **Activity board** — Nieuw: knop **Op prioriteit** in de Kanban-weergave. Aan: in elk vak staan de kaartjes met de hoogste prioriteit bovenaan (Hoog, Gemiddeld, Laag, en dan de kaartjes zonder prioriteit). Uit: de volgorde waarin je ze gesleept hebt. De app onthoudt je keuze per pc (punt van Kees).
- **Bovenbalk** — Nieuw (alleen Directie): een knop 👥 met het aantal mensen dat de app nu open heeft. Klik erop en je ziet per persoon op welke pagina hij staat en hoe lang al (verzoek van Peter).
- **Beheer** — Nieuw: **Netwerk (IP-adressen)**, de lijst met vaste IP-adressen per groep uit Access. Zoeken, filteren op groep, adressen toevoegen (met het eerste vrije adres van de groep als voorstel), wijzigen en verwijderen, en de groepen beheren. Alleen te zien met het nieuwe recht **Netwerk** (Werknemers ▸ Rechten) of als Directie. Wachtwoorden zijn alleen voor de Directie te zien. Eerst `Netwerk_MariaDB.sql` draaien (verzoek van Peter).
- **Offertes** — Nieuw: een **voorpagina** in het offertedocument. Zet de opmaakmodus aan, klik op de bovenste + en kies 📄 Voorpagina: er komt een pagina vóór het briefhoofd met een grote titel, de klant, het nummer en de datum. Zet er een plaatje bij en pas hem aan. De voorpagina gaat mee als je het document als sjabloon bewaart. Nieuwe blokken daarvoor: Titel (groot), Witruimte, en tekst links, gecentreerd of rechts (punt van Edwin).
- **Offertes** — Opgelost: in de lijst links was de regel onder de gekozen offerte (en het gekozen project) grijs op blauw en niet te lezen; die is nu wit (melding van Edwin).

## 20-11-2026

- **Offertes** — Verbeterd: het offertedocument is rustiger. Als je met de muis over het vel gaat verschijnt er niets meer; je typt gewoon in de tekst. Met de knop 🧩 Opmaak zie je de blokken en de + om er een toe te voegen, en klik je op een blok voor zijn knoppen en instellingen (verzoek van Peter).
- **Activity board** — Verbeterd: in de pop-up van een kaartje staat de uitleg niet meer als tekst onder of in het veld, maar achter een vraagteken: wijs of klik erop om hem te lezen. Dat geldt voor Benodigde tijd, Kaartnummer, Opmaak en de zes tekstvelden; de tekstvakken zijn nu leeg tot je er iets in typt (verzoek van Peter).
- **Activity board** — Nieuw: **koppelingen tussen kaartjes**, ook tussen twee boards: afgesplitst van / opgesplitst in, hangt af van / blokkeert, en zie ook. In de pop-up koppel je een kaart door te zoeken op nummer of titel; de koppeling staat op beide kaartjes met status en een link. Een kaartje dat wacht op een kaartje dat nog niet klaar is krijgt ⛔ wacht. In een tekst met opmaak wordt #123 een link naar kaart 123. Kan ook via de API. Eerst `ActivityBoard_Koppelingen_MariaDB.sql` draaien (verzoek van Gerard).
- **Activity board** — Nieuw: **opmaak in de tekstvelden** van een kaartje (Markdown): kopjes, vet en cursief, lijsten, code en links. Nieuwe kaartjes hebben het aan; bestaande kaartjes blijven precies zoals ze waren tot je in de pop-up het vinkje Opmaak aanzet. De tekst staat opgemaakt in beeld; met ✎ bewerken of dubbelklik pas je hem aan. Eerst `ActivityBoard_Opmaak_MariaDB.sql` draaien (verzoek van Gerard).
- **Activity board** — Nieuw: een **afvinklijst** per kaartje. In de pop-up voeg je punten toe (Enter), zo nodig onder kopjes, vink je ze af, pas je de tekst aan en versleep je ze. Op het kaartje staat de voortgang (bijvoorbeeld 12/35), en bij een afgevinkt punt zie je wie het deed en wanneer. Kan ook via de API. Eerst `ActivityBoard_Checklist_MariaDB.sql` draaien (verzoek van Gerard).
- **Offertes** — Verbeterd: heeft een offerte een offertedocument, dan is het offertebedrag (in de lijsten, bij het project en bij de offerte zelf) het totaal van de calculatie; na vastleggen het totaal van dat moment. Zonder document blijft het de som van de offerteregels. Draai `OfferteDocumenten_MariaDB.sql` nog een keer: er is een kolom bij gekomen (verzoek van Peter).
- **Offertes** — Verbeterd: in het offertedocument schuift alleen nog het vel; de pagina en de knoppenbalk blijven staan (verzoek van Peter).
- **Offertes** — Verbeterd: een plaatje plakken (Ctrl+V) in het offertedocument werkt nu ook als de cursor niet in een blok staat; het komt dan onderaan, boven de ondertekening (vraag van Peter).
- **Offertes** — Nieuw: in het offertedocument staat links een paneel met de **calculatie**. Sleep een deel naar het document en er komt een prijstabel van dat deel die gekoppeld blijft (dubbelklik zet hem onderaan). Knop 🧮 Calculatie toont of verbergt het paneel (verzoek van Peter).
- **Offertes** — Nieuw: **sjablonen** voor het offertedocument. Met 💾 Als sjabloon… bewaar je een document voor je eigen BV of voor alle BV's; bij een offerte zonder document kies je waarmee je begint. Eerst `OfferteSjablonen_MariaDB.sql` draaien (verzoek van Peter).
- **Offertes** — Nieuw: in het offertedocument kun je een **eigen tabel** zetten (cellen plakken uit Excel kan, met een kopregel en rechts uitgelijnde kolommen) en blokken **naast elkaar** zetten, bijvoorbeeld een plaatje naast een tekst: kies per blok hele breedte, 1/2, 1/3 of 2/3 (verzoek van Peter).
- **Offertes** — Nieuw: het **offertedocument**. Bij een offerte (knop 📝 Document, ook vanuit de calculatie) maak je de offerte als vrij document: eigen tekst, koppen en plaatjes, en prijstabellen die uit de calculatie komen en daaraan gekoppeld blijven. Per prijstabel kies je welk deel van de calculatie en hoe ver uitgeklapt; de klant ziet alleen verkoopbedragen. De PDF bij "PDF en versturen" is dan dit document, en bij Verstuurd wordt het vastgelegd met de cijfers van dat moment (verzoek van Peter). Eerst `OfferteDocumenten_MariaDB.sql` draaien.
- **Activity board** — Verbeterd: de pop-up met eigenschappen toont nu ook het kaartnummer (bijvoorbeeld #61), met een korte uitleg waar je het voor gebruikt (punt van Gerard).
- **Activity board** — Verbeterd: de pop-up is groter, en de tekstvakken groeien mee met de tekst, zodat je niet meer in een klein vak hoeft te schuiven (verzoek van Peter).
- **Werknemers** — Nieuw: op het tabblad API-sleutel staat de knop **Script voor PowerShell kopiëren**. Plak het script in PowerShell en druk op Enter: Claude op die pc is dan gekoppeld aan het Activity board. Het script werkt tien minuten en één keer, en je sleutel staat er niet leesbaar in (verzoek van Peter).
- **Artikelen** — Nieuw: in Artikelen ▸ Solar-prijzen kun je de prijs van Solar overnemen, per regel of in één keer voor alle kleine verschillen (tot en met 15%). Bij een groot verschil kies je eerst of Solar per stuk of per verpakking rekent; dat wordt onthouden. Elke wijziging staat in het logboek onderaan de pagina (verzoek van Peter).
- **Artikelen** — Nieuw: de app kan de Solar-prijzen elke week in het weekend zelf bijwerken: kleine verschillen worden overgenomen, grote blijven staan om na te kijken. Wie dat wil, krijgt er een melding van (Werknemers ▸ Meldingen ▸ Solar-prijzen bijgewerkt). Staat uit tot het wordt aangezet (verzoek van Peter).
- **Artikelen** — Nieuw: Artikelen ▸ Solar-prijzen. Een overzicht van alle artikelen die we bij Solar kopen, met onze prijs naast de actuele bruto- en nettoprijs van Solar en het verschil in procenten. Je filtert op duurder, goedkoper, gelijk of niet bekend bij Solar. Het is alleen een overzicht: er wordt niets gewijzigd (verzoek van Peter).

## 19-11-2026

- **Activity board** — Nieuw: de kaartjes waar je zelf aan toegewezen bent hebben altijd een opvallende amberkleurige rand, zodat je ze er meteen uit haalt. In de tabellen staat er een amberkleurige streep voor de regel (verzoek van Peter).
- **Projecten** — Opgelost: maken twee mensen tegelijk een project aan, dan krijgen ze niet meer hetzelfde projectnummer. De tweede krijgt de melding dat het nummer net gebruikt is, met het volgende vrije nummer al ingevuld (vraag van Peter).
- **Projecten** — Verbeterd: maak je een project aan zonder klant, dan krijg je daar eerst een melding van. Je kunt terug om een klant te kiezen, of bewust zonder klant aanmaken (verzoek van Peter).
- **Projecten** — Verbeterd: + Nieuw project opent nu een eigen venster in plaats van een blok boven de lijst. Een fout (bijvoorbeeld een ontbrekende omschrijving) staat in het venster zelf; Ctrl+Enter maakt aan, Escape sluit (verzoek van Peter).
- **Projecten** — Nieuw: bij + Nieuw project maak je meteen de werkorders aan. Je krijgt vijf regels; vink aan wat je wilt (minstens één) en geef elke aangevinkte werkorder een omschrijving. Met het vinkje **Inkoop toegestaan** erachter stel je dat veld van de werkorder meteen in (verzoek van Peter).
- **Werknemers** — Nieuw: op je eigen pagina staat het tabblad **Meldingen**, waar je zelf kiest waarover je een melding in de bel krijgt. De eerste keuze is **Activity board toewijzing** (een collega wijst je toe of maakt een activiteit voor je aan); die staat standaard aan (verzoek van Peter).
- **Activity board** — Nieuw: elk kaartje toont rechtsonder zijn kaartnummer (bijvoorbeeld #412). Dat is het nummer waarmee je een kaartje aanwijst, ook via de API (verzoek van Peter).
- **Activity board** — Verbeterd: een board wissen kan nu ook wie het board zelf heeft aangemaakt, niet alleen Directie. Het board van een collega wissen blijft voor Directie (punt van Gerard).
- **Werknemers** — Nieuw: op je eigen pagina staat het tabblad **API-sleutel** met je persoonlijke sleutel voor de API van het Activity board (voor Claude Code). De sleutel is verborgen tot je op Tonen of Kopiëren klikt; alleen jij ziet het tabblad (verzoek van Peter).
- **Activity board** — Nieuw: via de API kun je nu ook een board maken (een vrij board, of bij een project, werkorder of klant) en een board hernoemen. Bestaat het board al, dan krijg je dat terug in plaats van een tweede. Wissen blijft alleen in de app kunnen (punt van Gerard).
- **Algemeen** — Opgelost: een venster sluit niet meer als je er de muis in indrukt (bijvoorbeeld om tekst te selecteren) en hem naast het venster loslaat. Alleen een echte klik naast het venster sluit het nog (verzoek van Peter).
- **Activity board** — Verbeterd: tijdens het aftellen naar een nieuwe versie is de API dicht. Een aanroep krijgt dan een nette melding met het tijdstip en wanneer het weer kan, in plaats van halverwege te stranden (verzoek van Peter).
- **Facturen** — Nieuw: staat de leverancier van een factuur of bon nog niet bij Relaties, dan maak je hem aan vanuit het factuurvenster met **+ nieuwe relatie** (naast 🔍 zoeken, en bij "Niets gevonden"). De AI leest naam, adres, KvK, btw-nummer en bankgegevens van de factuur die in beeld staat; je kijkt het na en klikt Aanmaken, waarna hij meteen als leverancier is gekozen. Bestaat de relatie al, dan stelt het venster die voor (verzoek van Peter).
- **Algemeen** — Verbeterd: Escape sluit nu elk venster (pop-up) met een ✕ in de kop, ook direct na het openen als je er nog niet in geklikt hebt. Staat de cursor in een keuzelijst of klapt er eerst iets anders dicht, dan sluit de volgende Escape het venster (verzoek van Peter).
- **Activity board** — Verbeterd: elk kaartje heeft rechtsboven een icoontje om de eigenschappen te openen. Typ je een nieuwe kaart in een vak en druk je op Enter (of Klaar), dan gaan de eigenschappen meteen open. Enter opent het gekozen kaartje nu altijd, ook als de cursor er niet meer op staat (verzoek van Peter).
- **Activity board** — Nieuw: een API waarmee Claude Code binnen het MDE-netwerk het board kan lezen en bijwerken: boards en kaartjes zoeken, open kaartjes per persoon, kaartjes aanmaken (ook een hele lijst tegelijk) en wijzigen. Elke gebruiker krijgt een eigen sleutel; wat ermee gebeurt staat op zijn naam. Verwijderen kan alleen in de app. Uitleg in ActivityBoard-API.md (punt van Gerard).
- **Activity board** — Verbeterd: het bord en de tabellen lopen nu gewoon door, zonder eigen schuifbalk; je schuift met het werkscherm en de kolomkoppen blijven bovenin staan (verzoek van Peter).
- **Verbeterverzoeken** — Verbeterd: bij Tonen kun je nu ook alleen Nieuw, Gepland of Bezig kiezen (verzoek van Peter).
- **Algemeen** — Verbeterd: het menu links en de balk bovenin blijven altijd in beeld. Alleen het werkscherm krijgt een schuifbalk als de pagina niet past; op een andere pagina begin je weer bovenaan (verzoek van Peter).
- **Activity board** — Verbeterd: de kolommen Backlog en Next heten nu Voorstel en Geaccepteerd. Aan de kaarten zelf verandert niets (punt van Gerard).
- **Verbeterverzoeken** — Verbeterd: klik je op Bespreken, dan staat de cursor meteen in het tekstvak en kun je direct typen (verzoek van Peter).
- **Activity board** — Nieuw: maakt een collega een activiteit voor je aan, of wijst hij je aan een bestaande toe, dan krijg je een melding in de bel (📌). Een klik op de melding opent die activiteit op het board. Wijs je jezelf toe, dan komt er geen melding (punt van Gerard).
- **Ureningave** — Nieuw: dubbelklik in een leeg vak Start stelt de tijd voor: de eindtijd van de vorige regel, of 07:30 als de dag nog leeg is (punt van Arnold).
- **Ureningave** — Nieuw: loopt een nieuwe regel over een standaardpauze (10:00-10:15, 12:30-13:00, 15:00-15:15), dan vraagt de app bij het opslaan of de pauzes ertussenuit moeten. Ja maakt er losse regels van met de pauzes ertussenuit, nee slaat de regel op zoals hij is ingevuld (punt van Arnold).
- **Verbeterverzoeken** — Verbeterd: de indiener krijgt alleen nog een bericht als zijn verzoek is afgehandeld, dus als de status Gedaan of Afgewezen wordt. Bij Gepland, Bezig of een losse reactie komt er geen bericht meer (verzoek van Peter).
- **Activity board** — Verbeterd: in het venster van een activiteit staan bij Type en Onderwerpen alleen nog de gekozen waarden, elk met een kruisje om hem eraf te halen; toevoegen gaat met een keuzelijst, net als bij Toegewezen aan. Eerst stonden alle types en onderwerpen er als knoppen (punt van Gerard).
- **Activity board** — Nieuw: bij een activiteit staat de initiator: wie hem aanmaakte. Zo weet de uitvoerder bij wie hij met vragen terecht kan. Hij staat in het venster van de activiteit, als kolom in de tabellen en in de export naar Excel. Bestaande activiteiten hebben hem ook al (punt van Gerard).
- **Niet doorgezette bestellingen** — Verbeterd: de hele regel opent de bestelling in een nieuw venster, niet alleen het PO-nummer (verzoek van Peter).
- **Verbeterverzoeken** — Nieuw: in het gesprek onder een verzoek kun je plaatjes meesturen met je bericht: plak een schermafdruk met Ctrl+V in het tekstvak, of kies een bestand (hoogstens drie per bericht). In de berichtenbox (de bel) kon dat al (verzoek van Peter).
- **Algemeen** — Nieuw: Ctrl+Enter verstuurt of bevestigt, zonder naar de knop te gaan: bij een idee indienen (het lampje), een nieuw verbeterverzoek, een bericht aan een collega, een bestelling afkeuren en een nieuwe urenregel opslaan. In het gesprek onder een verbeterverzoek werkte het al (verzoek van Peter).
- **Activity board** — Verbeterd: het bord met de kaarten gebruikt altijd de hele breedte van het scherm; de kolommen verdelen die breedte, zodat er op een gewoon scherm geen schuifbalk onder het bord staat. De eigenschappen van een activiteit openen in een venster midden in beeld: dubbelklik op de kaart (of Enter), of rechtermuisknop en Openen. Eén klik kiest de kaart alleen (rode rand). In dat venster staan links de eigenschappen en rechts de tekstvelden (verzoek van Peter).
- **Betalingen klaarzetten** — Nieuw: een zoekvak. Zoek op leverancier, factuurnummer, bedrag, omschrijving, IBAN of datum; meerdere woorden mogen. Zoeken verandert niet wat er betaald wordt: wat aangevinkt is blijft aangevinkt, en onderaan staat hoeveel daarvan buiten de zoekopdracht valt. Met een zoektekst werken Selecteer alles, Niets en Alleen volledige regels op wat er in beeld staat (verzoek van Michiel).
- **Ureningave** — Opgelost: in de keuzelijst Tarief stonden lege regels. Die komen uit lege regels in de tabel met tariefsoorten; de app laat ze nu weg (melding van Peter).
- **Ureningave** — Opgelost: "Boek 8 uur" (en "Woon-werk km") liet de pagina vastlopen. De knoppen boekten op een werkorder die niet bestaat. Ze gebruiken nu de werkorders uit de instellingen, controleren eerst of die werkorder bestaat en open is, en geven anders een melding. Na het boeken staat erbij op welke werkorder het gezet is (punt van Gerard).
- **Ureningave** — Verbeterd: de lege regel staat al open, je hoeft niet eerst op "+ Nieuwe regel" te klikken. Na opslaan staat de cursor in de volgende lege regel (verzoek van Peter).
- **Ureningave** — Verbeterd: na kopiëren (⧉ achter een regel, of "Kopieer dag" bovenin voor de hele dag) blijft onder de tabel staan wat er gekopieerd is, met de knop om het op de gekozen dag te plakken. De plakknop bovenin is dan blauw (punt van Gerard).
- **Activity board** — Nieuw: een achtste kolom Geannuleerd, achter Wordt niet opgelost. Een geannuleerde activiteit telt als klaar en staat ook bij Voltooid (verzoek van Peter).
- **Activity board** — Verbeterd: bij "Board openen of maken" staan de nieuwste projecten (of open werkorders) meteen in een lijst om uit te kiezen; typen zoekt zoals voorheen. Achter een project dat al een board heeft staat "board" (punt van Gerard).
- **Verbeterverzoeken** — Nieuw: je eigen verzoek kun je intrekken zolang het nog open staat (knop Intrekken onder de status). Het krijgt de status ingetrokken en staat onder het filter Ingetrokken; wie er al mee bezig was, krijgt een bericht (punt van Gerard).
- **Ureningave** — Verbeterd: in de vakken Start en Eind kun je alleen nog cijfers en een dubbele punt typen (een punt of komma wordt de dubbele punt); in Uren en KM alleen cijfers en een komma. Snel typen blijft werken: 8 wordt 08:00, 830 wordt 08:30. Een tijd die niet bestaat (99, 1:75) geeft een melding en de oude tijd blijft staan; eerst werd het vak stil leeggemaakt (punt van Gerard).
- **Service** — Opgelost: in "Wie werkte aan dit project" staan de uren met twee decimalen. Een kwartier is dus 0,25 en niet meer 0,3 (punt van Gerard).
- **Bestellingen** — Verbeterd: de knoppen boven een bestelling staan op een vaste plek en verspringen niet meer als de status verandert. Er staan altijd dezelfde vier: mailen, de volgende stap (Volgende / Besteld / Gereed), Afkeuren en Genereer officiële order. Wat in deze status niet kan, is grijs; het wolkje zegt waarom. Genereer officiële order kan in deze balk nu vanaf In bestelling, net als op het tabblad Documenten (verzoek van Peter).
- **Activity board** — Nieuw: rechtermuisknop op een kaart of een regel in de tabel geeft een menu: openen, status en prioriteit zetten, aan mij toewijzen, dupliceren en verwijderen (met Ongedaan maken) (verzoek van Peter).
- **Activity board** — Nieuw: naast de filter "Toegewezen aan" staat de knop Markeren. Staat die aan, dan blijven alle kaarten staan en lichten de kaarten van de gekozen persoon op (de rest wordt grijs). Bovenaan de lijst staat "Ik", zodat je snel ziet wat er voor jou open staat. De keuze voor Markeren wordt op je pc onthouden (verzoek van Peter).
- **Activity board** — Nieuw: bij een activiteit kun je invullen hoeveel tijd nodig is om hem uit te voeren (veld Benodigde tijd in het paneel van de activiteit). Typ uren (1,5), of 1:30, 45m of 2d (een dag telt als 8 uur). De tijd staat op de kaart, in de tabellen (kolom Tijd nodig, met onderaan het totaal en wat nog open staat) en in de export naar Excel. Boven elke kolom en bij elk onderwerp op het bord staat de som (verzoek van Edwin).

## 18-11-2026

- **Vragen aan AI** — Verbeterd: de naam van een klant of leverancier hoeft niet meer precies te kloppen. "VA Imaging" vindt nu ook VA-Imaging, "bolcom" vindt bol.com, "Wurth" vindt Würth, en een tikfout als "Omrom" wordt Omron. Het antwoord zegt op welke naam gezocht is. Lijkt er niets op, dan meldt de AI dat de naam niet gevonden is en noemt hij namen die in de buurt komen, in plaats van te zeggen dat er geen facturen zijn (verzoek van Peter).
- **Test PCB** — Nieuw (MDE Agent 1.27.0): Parameters laden werkt nu ook met de parameterlijst (.txt) die de ISMC/Mosrac-software exporteert, zoals MPRA-2_v0.0.1.txt. De agent schrijft alleen de instellingen die anders zijn en slaat ze op in de drive. Meetwaarden, commando's en wat bij één exemplaar hoort (commutatie, nulpunt, adres) gaan niet mee; wijkt zo'n waarde af, dan staat dat in het logboek. Met Vergelijken zie je wat in de drive anders is dan in de lijst, zonder iets te schrijven. Na het laden de drive uit en weer aan zetten (verzoek van Peter).
- **Compressor** — Nieuw: de pagina (ook op de telefoon) toont de systeemdruk van de perslucht in bar, elke vijf seconden ververst (verzoek van Peter).
- **Calculaties** — Opgelost: kies je bij een urenregel een andere activiteit (rol), dan verandert de kostprijs nu mee naar het tarief van die activiteit. Eerder bleef het tarief van de vorige activiteit staan. Had je zelf een andere kostprijs ingevuld, dan wordt die ook vervangen, met een melding waarin de oude prijs staat (melding van Freek).
- **Uitgaande facturen** — Nieuw: knop "Genereer credit" bij een verstuurde factuur, in het paneel rechts en onderin het factuurvenster. Na een bevestiging maakt de app een creditfactuur met een eigen nummer: zelfde klant, BV, project, PO-nummer en regels, met het bedrag negatief en als omschrijving "Credit factuur <nummer>: …". De credit staat als concept in de lijst, zodat je hem nog kunt nakijken, aanpassen en versturen. De app waarschuwt als er al een credit voor die factuur lijkt te zijn (verzoek van Edwin).
- **Uitgaande facturen** — Verbeterd: de btw van een creditfactuur is voortaan precies min de btw van de factuur. Met de oude regel uit Access kon dat een cent schelen. Credits van vóór vandaag blijven zoals ze zijn.
- **PO klant** — Verbeterd: maak je vanuit een termijn van een PO een factuur (＋ Factuur), dan staat het project van de PO al op de factuur. Je hoeft het daar niet nog een keer te kiezen (verzoek van Edwin).
- **Calculaties** — Nieuw: knop "Artikelen plakken…". Plak een lijst met artikelcodes, typenummers of omschrijvingen (één per regel, uit Excel mag er een kolom met het aantal en een omschrijving bij) en de app zoekt ze op in de artikellijst. Je ziet eerst per regel wat er gevonden is, met de kostprijs: "gevonden", "kijk na" (dan kies je zo nodig een ander artikel uit het lijstje) of "niet gevonden". Daarna komen het materiaalregels in de groep waar je staat. Een regel zonder artikel komt er als tekst in, zonder prijs (verzoek van Freek).
- **Calculaties** — Verbeterd: bij het zoeken naar een artikel gaat het artikel met precies die code vóór een artikel dat hem alleen als fabrikantcode heeft, en een artikel met "NIET MEER GEBRUIKEN" in de code zakt onder zijn opvolger.
- **Calculaties** — Nieuw: bij een regel "Materiaal / overig" zoek je in de artikellijst om de kostprijs op te halen. Typ in de omschrijving en er verschijnt een lijst met artikelen en hun kostprijs; met ↑ ↓ en Enter of een klik kies je er een, en kostprijs (en naam) worden ingevuld. Het zoeken is slim: losse delen van de tekst (gescheiden door spaties of streepjes) tellen als aparte zoektermen, dus "NX-PF0630", "nx pf0630" en "nxpf0630" vinden hetzelfde artikel, en "omron voeding 24v 240w" vindt de voedingen die daar het best bij passen. Dubbelklik op de omschrijving (of ⋯ ▸ Artikel zoeken) opent een uitgebreid zoekvenster met MDE-nummer, merk, leverancier en tot 100 treffers. Houd de muis op de kostprijs om te zien uit welk artikel hij komt (verzoek van Peter).
- **Bestellingen** — Nieuw: knop "📄 Genereer officiële order" (zoals in Access). Hij maakt van een bestelling die In bestelling staat (of verder is) het officiële orderdocument als PDF, PO-nummer.pdf, in de opmaak van onze facturen: leverancier met contactpersoon, de regels met prijs en korting, het ordertotaal, de melding op het orderformulier, het afleveradres, je naam, functie en handtekening, en de voorwaarden. De PDF komt bij Documenten van de bestelling. In "✉ Bestelling versturen…" staat een vinkje om hem mee te sturen, met Bekijken voor een voorbeeld; bij een leverancier met "Genereer automatisch inkoopopdracht" (Relaties) staat dat vinkje al aan (verzoek van Peter).
- **Test PCB** — Opgelost: een testrecept voor een CoE-drive (eRob, ISMC …) stopte meteen met "geen MDE-slave". Zo'n recept loopt nu gewoon, met SDO's.
- **Test PCB** — Nieuw (MDE Agent 1.26.0): in een testrecept kan een object een "bit" hebben. Zo zie je bijvoorbeeld de zes ingangen van een ISMC-drive als losse lampjes aan/uit, en zet elke schakelaar alleen zijn eigen uitgang. Na het recept, ook na Stop, gaan die uitgangen weer uit. Voorbeeldrecept voor de ISMC: `MdeAgent/voorbeelden/ismc-recept-io.json`.
- **Controllertypen** — Verbeterd: het protocol "EtherCAT CoE / eRob (CiA402)" heet nu "EtherCAT CoE (CiA402: eRob, ISMC …)", want het geldt voor elke CiA402-drive op EtherCAT. Bestaande types blijven ongewijzigd.
- **Producten** — Verbeterd: bij Techniek ▸ Posities is de keuzelijst voor het controllertype smaller, staat ✎ bewerken ernaast in plaats van eronder en staat het ✕ er direct achter.

## 14-11-2026

- **Producten** — Verbeterd: in de opbouw staat bij elk item op het bovenste niveau een nummer (1, 2, 3 …), ook als er nog niets onder een item hangt. Een gewone stap krijgt een licht bolletje, een hoofdfase het gevulde.

## 13-11-2026

- **Zoeken** — Verbeterd (punt van Peter Verschuure): na een klik op Zoeken (of Ctrl+K) staat de cursor meteen in het zoekveld, zodat je direct kunt typen.
- **Bestellingen** — Verbeterd (punt van Tim): bij Importeren ▸ Uit andere bestelling ga je met **← Terug naar de zoekresultaten** terug naar je zoekopdracht, zonder opnieuw te zoeken; de bestelling die je net bekeek is geel gemarkeerd. Ook na Annuleren blijft de laatste zoekopdracht staan als je het venster opnieuw opent.
- **Bestellingen** — Opgelost: een prijs met een punt (2.02) werd € 202,00. Een punt telt nu als komma: 2.02 en 2,02 zijn allebei € 2,02 (1.250 blijft twaalfhonderdvijftig). Geldt ook voor aantal en korting, voor de prijs bij Artikelen, de getalvelden in formulieren en de algemene instellingen.
- **Kabelconfigurator** — Verbeterd: de aanvraagtekening download je nu als PDF (knop ⬇ PDF). De knoppen Afdrukken en SVG zijn weg.
- **Kabelconfigurator** — Nieuw: Molex Mini-SPOX (2,5 mm, 2 t/m 8 pinnen) in de lijst van connectortypes. Draai KabelConnectoren_MariaDB.sql nog een keer om ze erbij te krijgen.
- **Kabelconfigurator** — Nieuw: knop **Artikelnummer aanmaken…** bij een kabel. In een tussenvenster vul je artikelcode, omschrijving, merk, fabrikantcode en groep in (al voorgesteld uit de kabel); het nieuwe artikelnummer komt bij de kabel en op de aanvraagtekening.
- **Kabelconfigurator** — Verbeterd: de aanvraagtekening is nu van MDE (logo, onze gegevens, ons artikelnummer en onze naam van de kabel). De naam en het nummer van LDZY staan er niet meer op, zodat je hetzelfde formulier bij elke kabelmaker kunt aanvragen.
- **Kabelconfigurator** — Nieuw: onder het veld AWG staat de doorsnede en een richtwaarde voor de maximale stroom per ader, ook voor het aantal aders dat bij elkaar ligt.
- **PDF maken** — Opgelost: met een nieuwere versie van Edge kon het maken van een PDF (factuur, offerte, orderbevestiging, pakbon) mislukken met "Edge heeft geen PDF gemaakt". De app wacht nu tot het bestand er echt staat.
- **Uitgaande facturen** — Nieuw: twee knopjes onder Documenten, **📄 Factuur** en **📎 Bijlage**, om de factuur en de urenbijlage meteen te bekijken. Bij een verstuurde factuur zie je de PDF die de klant kreeg; bij een nog niet verstuurde een voorbeeld van hoe hij nu wordt.
- **Kabelconfigurator** — Nieuw: vinkje **Aders vastlijmen aan de connector** (kaart Kabel), voor de hele kabel. Op de tekening komt het als eis voor LDZY en als gele markering bij de connectoren.
- **Kabelconfigurator** — Opgelost: opslaan overschreef steeds de geopende kabel, waardoor je geen tweede configuratie kon bewaren. Er zijn nu twee knoppen: **Wijzigingen opslaan** (werkt de geopende kabel bij) en **Opslaan als nieuwe kabel** (bewaart hem ernaast, onder een eigen naam).
- **Kabelconfigurator** — Nieuw: bij Draad kies je of er een kabel (alle aders in één mantel) of losse aders tussen de connectoren zit. Bij losse aders vervallen mantel, afscherming en krimpkous, en de tekening toont de aders los naast elkaar.
- **Bestellingen** — Nieuw: knopje ⧉ naast de titel van een bestelling zet het nummer (PO-12345) op het klembord.
- **Kabelconfigurator** — Nieuw: de connectortypes die we gebruiken staan in een eigen lijst. Kies bij P1 of P2 een type uit de lijst en familie, steek, pinnen, housing en terminal worden ingevuld; zelf invullen kan nog steeds. De lijst onderhoud je via de link Connectortypes beheren. Werkt na het script KabelConnectoren_MariaDB.sql.
- **Tools** — Nieuw: **Kabelconfigurator** (Tools ▸ Kabelconfigurator), eerste proefopzet. Stel een kabel op maat samen voor de kabelleverancier LDZY: connector of open eind aan elke kant, draad, lengte, krimpkous, bedrading met kleuren en getwiste paren. De tekening in de opmaak van LDZY (maten, Wiring Table, stuklijst, eisen, nummer) groeit mee en is af te drukken als PDF of te bewaren als SVG; de spec is als tekst te kopiëren voor de e-mail. Het LDZY-nummer (W2464-08-G020007) rekent zichzelf uit. Opslaan kan na het script Kabelconfiguraties_MariaDB.sql. Nog geen koppeling met Artikelen of een bestelling.
- **Menu** — Nieuw: Tools ▸ Kabelconfigurator. De plek staat er; de configurator zelf moet nog gebouwd worden.
- **Omroep** — Nieuw: gesproken meldingen op de Sonos-speakers (Beheer ▸ Omroep). Typ een tekst en laat hem meteen horen op de speakers die je kiest, of zet meldingen op vaste dagen en tijden in de tabel, zoals vrijdag om 9:00 "Hebben jullie allemaal een broodje besteld?". De muziek gaat even zachter en daarna vanzelf verder. Voor Beheer en Directie.
- **Bestellingen** — Verbeterd: Prijzen bijwerken uit de factuur werkt nu ook als de leverancier onze nummers niet op de factuur zet (bv. alleen "3D print part"). De regels worden dan gekoppeld op volgorde en aantal, met een waarschuwing om het na te kijken. En je kunt bij elke bestelregel zelf de regel van de factuur kiezen of verbeteren.
- **Broodjes** — Verbeterd: de vrijdaglijst van het Kaeswienkeltje sluit nu om 9:30 (was 10:00); daarna telefonisch.
- **Bestellingen** — Nieuw: **Prijzen bijwerken uit de factuur** (tab Facturen, knop ✨). De AI leest de gekoppelde factuur en zoekt bij elke bestelregel de prijs op. Je ziet eerst per regel wat er nu staat, wat er op de factuur staat en het verschil; daarna kies je welke regels worden bijgewerkt. Alleen prijs en korting veranderen, de aantallen niet. Wat de AI niet zeker weet of wat niet rond rekent staat niet vanzelf aangevinkt.
- **Bestellingen** — Nieuw: tab **Facturen** bij een bestelling: de facturen van de leverancier die eraan gekoppeld zijn, als tegels met een miniatuur, het factuurnummer, de datum, het bedrag en of hij betaald is. Klik op een factuur om hem te bekijken (alleen een voorbeeld; aanpassen en koppelen blijft bij Financiën). Iedereen kan dit zien. Directie en Finance hebben in dat voorbeeld een knop om door te klikken naar de factuur bij Inkomende facturen.
- **Bestellingen** — Nieuw: een bestelling die op Wacht op levering staat kun je nu in het bestelscherm **gereed melden** (knop Gereed ▸). Net als in Access komt de vraag of de geleverde aantallen gelijk moeten worden aan wat besteld is: Ja boekt wat nog openstaat als geleverd, Nee zet de bestelling alleen op Gereed, Annuleren doet niets. Je ziet eerst welke regels nog openstaan.
- **Bestellingen** — Verbeterd: de tab Documenten toont de bestanden als tegels met een miniatuur (PDF en afbeelding in het klein), en het vlak is hoger, zodat de bestelregels niet meer omhoog springen.
- **Bestellingen** — Nieuw: in het blokje Leverancier staat het telefoonnummer van de leverancier en van de contactpersoon, om erachteraan te bellen (klik om te bellen).
- **Bestellingen** — Nieuw: tegel **Niet doorgezet**: je eigen bestellingen die langer dan twee weken op Aanmaken of In bestelling staan. Zo blijft een bestelling niet hangen (en kan de factuur er straks aan gekoppeld worden). Onder de tegel staat hoeveel het er van jou zijn; in de lijst zie je of er al een factuur aan hangt, en met een klik op het PO-nummer open je de bestelling in een nieuw venster. Financial en Directie kunnen ook de lijst van iedereen of van één collega bekijken.
- **Menu** — Verbeterd: de tegel Verkooporders staat nu bij Projecten (onder Offertes en calculaties) in plaats van bij Bestellingen.
- **Financiën** — Nieuw: overzicht **Te laat betaald** (Financiën ▸ Te laat betaald): alle facturen aan klanten die verstuurd zijn, nog niet betaald en over de vervaldatum, per klant met wat er nog openstaat. Klik op een factuurnummer om de factuur in een nieuw venster te openen; 📄 opent de PDF. Wie het recht Financial of Directie heeft krijgt op werkdagen één keer per dag (vanaf 7 uur) een melding in de bel met het aantal en het bedrag; klikken opent het overzicht in een nieuw venster.
- **Uitgaande facturen** — Verbeterd: na het versturen van een factuur gaat het venster meteen dicht en komt er een groene melding "Factuur … is verstuurd" met een OK-knop, zodat je zeker weet dat het gelukt is. Ging er bij het bewaren iets mis, dan staat dat in de melding. (Wens van Edwin.)

## 12-11-2026

- **Bestellingen** — Nieuw: orderbevestigingen uit de inkooppostbus komen vanzelf bij de bestelling. De app kijkt op de achtergrond in inkoop@, zoekt in elk binnengekomen bericht een PO-nummer (PO-12345) en zet de PDF op het tabblad Documenten van die bestelling. Onder de knop "📥 Bevestigingen" staat wat er gekoppeld is, en wat niet vanzelf lukte kun je daar met de hand aan een bestelling hangen of negeren. (Moet eerst worden aangezet.)
- **Projecten** — Verbeterd: projectdocumenten krijgen een eigen plek in de opslag, zodat een project en een PO klant met hetzelfde nummer elkaars bestanden niet meer kunnen zien. De bestaande documenten gaan mee (na het script).
- **Artikelen** — Verbeterd: het venster dat je krijgt met het vergrootglas bij een artikel (bijvoorbeeld in Bestellingen) toont de foto nu groot over de hele breedte, en het lege vlak onderaan is weg. Een klik op de foto opent hem op ware grootte.
- **Projecten** — Nieuw: tabblad Documenten bij een project, zoals in Access. De documenten die daar al bij een project stonden, staan er meteen; toevoegen kan door te slepen of te kiezen, en een klik op de naam toont het document.
- **Projecten** — Nieuw: projectfoto's vanaf je telefoon. Op MDE mobiel ▸ Foto ▸ Projectfoto's kies je een werkorder of een project, geef je een onderwerp (dat geldt voor alle volgende foto's) en maak je foto's, met een notitie per foto als je wilt. Ze staan daarna in de grote app bij het project op het nieuwe tabblad Foto's, per onderwerp.
- **MDE mobiel** — Verbeterd: Foto opent nu een eigen menu met Projectfoto's en "Voor de pc" (de foto voor een scherm dat erop wacht).
- **MDE mobiel** — Verbeterd: het startscherm heeft nu een menu: Gebouwbeheer (verlichting, zonwering, compressor, alarm), Bestellen (scannen naar batch), Foto en Bonnetje. Elke pagina heeft bovenaan een link terug naar zijn menu, en linksboven staat het echte MDE-logo.
- **Inkomende facturen** — Nieuw: een papieren factuur fotograferen met je telefoon. Klik in het factuurvenster op "📱 Foto met telefoon", open op je telefoon MDE mobiel ▸ Foto (of scan de QR-code) en maak de foto: hij staat meteen bij de factuur en wordt uitgelezen zoals een PDF.
- **Producten** — Nieuw: programmeren en testen in de fases (voorstel van Sjoerd). Bij een producttype kies je bij Techniek ▸ Stappen per blok (uitlezen, programmeren, testen, node-adressen, duurtest) in welke fase het hoort. Bij een exemplaar staat het blok dan in die fase op het tabblad Opbouw (uitklappen) en is het daarbuiten op slot: zo haal je geen duurtest op bij een robot die net is aangemaakt. Met het recht Productcorrectie kun je een blok toch buiten zijn fase gebruiken, bijvoorbeeld om een product dat gereed is nog eens uit te lezen.
- **Producten** — Nieuw: invullen in de fase (voorstel van Sjoerd). Bij een producttype kies je per attribuut en per regel van de stuklijst in welke fase van de opbouw het wordt ingevuld. Bij een exemplaar staat het dan in die fase op het tabblad Opbouw: daar vul je het attribuut in of koppel je het halffabricaat. Een verplicht attribuut dat leeg is of een halffabricaat dat nog ontbreekt houdt Fase klaar tegen.
- **Producten** — Verbeterd: bij een exemplaar staan Samenstelling, Attributen en Documenten nu samen op het tabblad Info. Wat bij een fase hoort is daar alleen te lezen; met het nieuwe recht Productcorrectie (Werknemers ▸ Rechten) kun je het met "Corrigeren" toch wijzigen, en dat komt in de historie. Wat geen fase heeft blijft invulbaar zoals voorheen.
- **Producten** — Nieuw: bij node-adressen schrijven controleert de app eerst de serienummers op de bus (voorstel van Sjoerd). Horen de prints bij een andere robot dan je gekozen hebt, dan wordt er niets geschreven en zie je bij welke robot ze wel horen. In het venster staat per slave bij welk halffabricaat hij hoort.
- **Producten** — Nieuw: bij het ophalen van de duurtest kijkt de app of het serienummer in de log van de testrig bij het gekozen product hoort; een log van een ander serienummer wordt niet opgeslagen. Dit werkt zodra de PLC het serienummer in de log zet (een regel als "Serienummer=32").
- **Producten** — Opgelost: een document bij een stap van de opbouw kon ook bij het bezoekverslag met hetzelfde nummer terechtkomen (en omgekeerd). Er stonden nog geen documenten, dus er is niets kwijt of verplaatst.
- **Producten** — Nieuw: bij de opbouw van een exemplaar kun je een fout melden (voorstel van Sjoerd). De opbouw gaat dan op slot tot de fout is opgelost; bij het oplossen leg je vast wat er gedaan is, met foto's als je wilt. In de exemplarenlijst staat een ⚠ bij een exemplaar met een open fout.
- **Producten** — Nieuw: terug naar een fase, bijvoorbeeld na het vervangen van een print. De vinkjes van die fase en van alle fases erna vervallen (bij de stap blijft staan wie hem eerder afvinkte) en je doorloopt ze opnieuw of slaat een fase over. Iedereen mag dit, met een reden; die komt in de historie.
- **MDE mobiel** — Nieuw: je telefoon als camera. Klik op de pc bij een fout op "📱 Met telefoon", open op je telefoon MDE mobiel ▸ Foto (of scan de QR-code) en maak de foto: die staat meteen op het scherm van de pc.
- **Producten** — Nieuw: een todo-punt kan bij een fase van de opbouw horen ("＋ Todo voor deze fase", of de keuze Fase op de tab Todo). Het staat dan in die fase en moet gereed zijn voordat je de fase afrondt.
- **Producten** — Verbeterd: de opbouwboom van een producttype (tab Opbouw) bedien je nu zoals de calculatieboom, zonder rij knopjes per regel: slepen met de greep ⠿ (boven of onder een regel = ervoor of erna, op een regel = eronder hangen), sneltoetsen (Ctrl+Enter nieuw item, Ctrl+Shift+Enter nieuw item eronder, Alt+Shift+←/→ uit- en inspringen, Alt+↑/↓ schuiven) en een rechtermuismenu voor de rest (verplicht, op volgorde, documenten, verwijderen). Fases kun je in- en uitklappen.
- **Calculaties** — Nieuw: een calculatie wissen (zolang hij niet bevroren is en er geen werkorders uit gemaakt zijn) en daarna opnieuw maken of importeren; en exporteren als JSON-bestand, om een kopie te bewaren of buiten de app verder te werken.
- **Projecten** — Nieuw: tabblad Offertes bij een project, met de offertes van dat project (status, datum, maker, bedrag) en knoppen om de offerte of de calculatie te openen.
- **Algemeen** — Verbeterd: 🆕 Nieuw verschijnt nu bij elke publicatie met iets nieuws, ook als dat vaker op één dag is; op de pagina Wat is er nieuw staat het label "nieuw" bij precies de regels die je nog niet zag.
- **Calculaties** — Nieuw: een calculatie die buiten de app in de calculatieboom is gemaakt (JSON-bestand) importeren bij een offerte die nog geen calculatie heeft; je ziet eerst een samenvatting met uren, kostprijs en verkoop (verzoek van Edwin).
- **Producten** — Nieuw: opbouw in fases (voorstel van Sjoerd). Bij een MPR-robot werk je acht fases van boven naar beneden af: afgeronde fases zijn ingeklapt, alleen in de actieve fase kun je afvinken en latere fases staan op slot. Een fase rond je af met "Fase klaar" of sla je over. De eindcheck is de laatste fase.
- **Producten** — Nieuw: elke regel in de historie krijgt de fase waarin hij viel; je kunt op fase filteren en de fase achteraf aanpassen.
- **Producten** — Nieuw: fases, subfases en stappen staan in één opbouwboom, die je bij het producttype (tabblad Opbouw) onderhoudt: items toevoegen, verschuiven, in- en uitspringen. Per fase of subfase stel je in of wat eronder hangt op volgorde moet. De losse tabbladen Eindcheck zijn opgegaan in de boom.
- **Menu** — Verbeterd: de grijze tegels "in Access" zijn weg; je ziet alleen nog wat in de app werkt. See Electrical en Energie (nog zonder schermen) staan daardoor ook niet meer in het menu.

## 11-11-2026

- **Banktransacties** — Nieuw: de export van iBanFirst importeren (euro-, dollar- en pondrekening). Bedragen in dollar en pond staan in de lijst met $ of £ in plaats van €.
- **Algemeen** — Opgelost: na een update van de app moest je opnieuw inloggen voordat mailen weer werkte, en een half verstuurde mail was dan weg. De Google-aanmelding blijft nu bewaard. Is hij toch verlopen, dan vraagt de app je opnieuw aan te melden in een klein venster en gaat de mail daarna gewoon weg. De eerste keer vraagt Google nog één keer om toestemming.
- **Bankrekeningen** — Nieuw: creditcards als rekening (soort 💳 Creditcard, met het kaartnummer als nummer) en "Afgerekend via" voor de betaalrekening waarvan de kaart wordt afgeschreven.
- **Banktransacties** — Nieuw: de creditcard-export van de Rabobank importeren; kaarttransacties koppel je net zo aan facturen en grootboek als gewone transacties.
- **Banktransacties** — Opgelost: importeren in de app stopte met "Data too long for column 'Importdatum'".
- **Banktransacties** — Verbeterd: tijdens het importeren een voortgangsbalk met percentage en het aantal regels.
- **Banktransacties** — Nieuw: een afschrijving zonder factuur toch verantwoorden met "Koppeling aanmaken (factuur zonder bon + PO)": kies leverancier en werkorder, eventueel een omschrijving, en de app maakt de factuur (op betaald, zonder btw) en een PO onder de werkorder en koppelt ze.
- **Service** — Nieuw: kopje Service in het menu. Bij een storing een klant en project kiezen en zien wie eraan werkte, met het aandeel in de uren en wie de software deed (verzoek van Michiel).
- **Service** — Nieuw: een storing of verzoek doormailen naar een of meer mensen uit de lijst (vinkjes of ✉ achter de naam), met wie belde, wanneer, het telefoonnummer en de omschrijving.
- **Service** — Verbeterd: een melding afvinken (of weer open zetten) vraagt eerst of je het zeker weet.
- **Service** — Opgelost: de bevestiging na het mailen van een melding vulde de hele hoogte van het scherm; nu een klein blokje rechtsboven dat vanzelf verdwijnt.
- **Service** — Nieuw: meldingen worden opgeslagen (ook zonder mail met "Alleen opslaan"). Bovenaan staan de open meldingen, bij een project alle meldingen van dat project, en met ✓ Afgehandeld vink je ze af.
- **Mobiel** — Opgelost: op een telefoon viel de vraag "mobiel verder?" buiten beeld, en na "Volledige app gebruiken" kon je niet meer terug. Nu staat de vraag linksboven en heeft de volledige app op een telefoon de knop 📱 Mobiele weergave.
- **Banktransacties** — Nieuw: filter Facturen (Alle / Zonder factuur / Met factuur) om bijvoorbeeld alleen de nog niet verantwoorde transacties te zien; aantal en totaal bovenin volgen het filter.
- **Algemeen** — Nieuw: deze pagina Wat is er nieuw; bovenin verschijnt 🆕 Nieuw als er iets veranderd is sinds je vorige bezoek.
- **Artikelen** — Nieuw: knop 🛒 In orderbatch in het artikeldetail, met aantal (per verpakking), werkorder en opmerking; zat ook in Access (verzoek van Stein).
- **Artikelen** — Verbeterd: artikelen en samenstellingen wijzigen kan nu met het nieuwe recht Artikelbeheer (of Directie); wie niet aan een werknemer gekoppeld is, kan alleen nog kijken.
- **Bestellingen** — Nieuw: 📦 Pakbon maken vanuit een bestelling, om mee te geven als iemand de spullen wegbrengt (bijvoorbeeld naar de anodiseerder).
- **Bestellingen** — Nieuw: Importeren ▸ Uit andere bestelling: regels (en desgewenst de tekeningen) overnemen uit een eerdere bestelling, zoeken ook op besteller ("Jansen Leon").
- **Bestellingen** — Verbeterd: de knoppen boven de regels zijn even hoog.
- **Banktransacties** — Nieuw: een factuur zelf zoeken en koppelen in het detail; voorstellen letten op nummer, bedrag, IBAN en datum.
- **Banktransacties** — Nieuw: ongekoppelde transacties in één keer nalopen en koppelen; betalingscheck kijkt ook naar het rekeningnummer.
- **Banktransacties** — Nieuw: grootboekrekening per afschrift kiezen.
- **Banktransacties** — Verbeterd: rustiger detailvenster, regels dichter op elkaar, kolom Tegenpartij gevuld.
- **Banktransacties** — Opgelost: een nieuwe rekening zonder nummer toonde alle transacties.
- **Bankrekeningen** — Nieuw: eerst een BV kiezen, dan zie je alleen de rekeningen van die BV.
- **Relaties** — Nieuw: tab Bankrekeningen met alle IBAN's van een relatie (toevoegen, wijzigen, standaard kiezen); alleen zichtbaar voor Financial en Directie.
- **Relaties** — Verbeterd: verwijzingen (contactpersoon, taal, verantwoordelijke, verzendadres) als keuzelijst; activiteiten als vinkjes.
- **Grootboekrekeningen** — Nieuw: lijst van grootboekrekeningen onderhouden en inlezen uit Excel (.xlsx, .xls, HTML en CSV); compacte lijst.
- **Inkoopfacturen** — Opgelost: Doorbelasten toont 100% of 0% in plaats van 1.
- **Factuur-inbox** — Opgelost: foto's die in de mail zelf staan worden ook gelezen; opnieuw proberen als het uitlezen even niet lukt; mails zonder factuur te verbergen of te negeren.

## 10-11-2026

- **Calculaties** — Nieuw: de calculatieboom per offerte in de app, met overzichtsboom; werkorders aanmaken zodra de klant akkoord geeft.
- **Uren invoer** — Nieuw: uren boeken op de delen van een werkorder.
- **Banktransacties** — Nieuw: gekoppelde facturen zien, dubbelklik voor details; eerst de BV kiezen, dan de rekening.
- **Bestellingen** — Nieuw: BV op inkooporders; blok Besteller in de zijkolom.
- **Projecten** — Nieuw: BV-filter en BV bij een nieuw project (alleen een BV met "Mag bestellen").
- **Voorraad** — Nieuw: voorraad per BV (kaarten, filter, kolom en Excel); lokaties beheren.
- **Factuur-inbox** — Nieuw: al ingevoerde facturen weghalen; vanuit Liquiditeit doorklikken naar de factuur.
- **Producten** — Verbeterd: Todo-overzicht gegroepeerd per werkzaamheid.
- **MDE Agent** — Nieuw: agent installeren vanuit de app (Tools ▸ MDE Agent); de installatie vraagt altijd om het token.
- **Algemeen** — Opgelost: de calculatieboom stond bij sommige adressen op alleen lezen.

## 9-11-2026

- **Verkooporders** — Nieuw: order met regels en orderbevestiging, bestellen bij de leverancier, pakbon en factuur (ook in delen).
- **BV-structuur** — Nieuw: aandeelhouders, opgeheven BV's en documenten, als organigram; documenten afgeschermd.
- **Liquiditeit** — Nieuw: per BV via de boom; vaste lasten per BV.
- **Verzekeringen** — Nieuw: verzekeringen met polissen en een herinnering voor de opzegdatum.
- **Nacalculatie** — Verbeterd: urenregels over de volle breedte.
- **Projecten** — Verbeterd: tab Inventor weggehaald.
- **Producten** — Opgelost: een extra slave (swivel) blokkeert het herkennen niet meer.
- **Algemeen** — Nieuw: melding als de Vault-backup achterloopt (volgens het schema ma t/m vr).

## 6-11-2026

- **Werkplekken** — Nieuw: startcode voor wie geen Google-account heeft; per werkplek wie er mag werken; inlener in Uren invoer.
- **Werknemers** — Nieuw: werknemer toevoegen (HRM en Directie).
- **Tools** — Nieuw: Fusion-add-in en Inventor-add-in installeren vanuit de app; recht Fusion voor de schermen onder Tools ▸ Fusion.
- **Verbeterverzoeken** — Nieuw: gesprek per verzoek, met melding in de bel.
- **Nacalculatie** — Nieuw: tab Per leverancier.
- **Producten** — Verbeterd: samenstelling inklapbaar, historie compacter.
- **Broodjes** — Verbeterd: de vrijdaglijst sluit om 10:00; oude lijsten staan achter Eerdere lijsten.
- **Algemeen** — Opgelost: berichtenvenster weer leesbaar; knoppen op de telefoon in donker zonder grijze rand.

## 5-11-2026

- **Uitgaande facturen** — Nieuw: deelbetalingen vastleggen (bijvoorbeeld 90% betaald, 10% ingehouden).
- **Producten** — Nieuw: samenstelling als boom naast het detail, lijsten schaalbaar met sleepgrepen, historie per exemplaar kiezen en zelf een regel toevoegen.
- **Producten** — Nieuw: programmeren en dual motion via een product; verkeerd exemplaar herkennen met een melding; detecteren ook op de werkplek.
- **Producten** — Verbeterd: de keuze staat in de adresbalk, zodat Terug in de browser werkt.
- **Bestellingen** — Nieuw: artikel zoeken bij de artikelcode (standaard of maakdelen); een lege regel wissen zonder vraag.
- **Algemeen** — Verbeterd: menuschermen met iconen en grotere tegels.

## 4-11-2026

- **Uren invoer** — Nieuw: losse regels kopiëren en plakken, ook meerdere tegelijk.
- **Uitgaande facturen** — Nieuw: regels overnemen uit een pakbon.
- **Producten** — Verbeterd: parametersets op volgorde van positie; EEPROM volgens ETG.2010 (agent 1.25.0).

## 29-10-2026

- **Projecten** — Nieuw: projectteam met rollen.
- **Producten** — Nieuw: dynamic phasing (preset); motiontest-tabellen over de volle breedte.
- **Producten** — Opgelost: Techniek-vinkjes verliezen de verbinding niet meer.

## 27-10-2026

- **Bestellingen** — Nieuw: zoeken in bestelregels.
- **Projecten** — Nieuw: van een project naar de PO van de klant klikken en terug.
- **Producten** — Nieuw: drive-testen tonen motorstroom en encoderstatus (agent 1.22–1.23).
- **Algemeen** — Nieuw: aankondiging "nieuwe versie over … minuten" bovenin, zodat je je werk kunt afmaken.

## 24-10-2026

- **Projecten** — Nieuw: kostenbegroting per project, voortgang tegen de begrote kosten.
- **Activity board** — Nieuw: werkorder, onderwerpen met bijlagen, boom, PO uit een PDF met AI; board wissen (Directie).
- **Broodjes** — Nieuw: broodjes bestellen bij het Kaeswienkeltje.
- **Producten** — Nieuw: werkorderfilter en tab Typeplaatje; de exemplarenlijst toont het type en ververst statussen.
- **Producten** — Nieuw: een todo-punt overal in één keer hernoemen; bevestiging bij gereed melden (verzoek van Tim Franke).
- **Nacalculatie** — Nieuw: subwerkorders in nacalculatie en urenimport; laatst bekend kostprijstarief als er voor die datum geen is.
- **Mail** — Verbeterd: je Gmail-handtekening onder factuur-, bestel- en offertemails.
- **Scannen** — Opgelost: labels met "]C1" ervoor worden herkend.
- **Algemeen** — Verbeterd: tekstvakken groeien mee; rustigere melding bij het uitlezen.

## 22-10-2026

- **Verbeterverzoeken** — Nieuw: lampje 💡 bovenin om een idee in te dienen, met schermafdrukken; lijst voor iedereen en een bericht bij een nieuwe status.
- **Berichten** — Nieuw: berichtenbox in de bel, berichten (met plaatjes) aan collega's, berichtgeluid; videobellen met collega's.
- **Projecten** — Nieuw: tabs Budget en Budget verdeling (uit Access); voortgang per project (OHW).
- **PO klant** — Verbeterd: project verplicht; het PO-bedrag komt als budget bij het project.
- **Uitgaande facturen** — Nieuw: aan een project koppelen.
- **Vragen aan AI** — Nieuw: gesprekken privé, met delen en wissen.
- **Producten** — Nieuw: recht MagFirmware, waarschuwing bij teruggevallen firmware, controle na het laden, afgekeurd niet inbouwen; Techniek alleen door Directie te wijzigen.
- **Uren invoer** — Verbeterd: vraagt bij weggaan als er nog iets niet opgeslagen is.
- **MDE Agent** — Nieuw: tray-icoon; lopende taak zichtbaar en te stoppen; installer downloaden.

## 21-10-2026

- **Producten** — Nieuw: testrecepten met een venster voor de lopende stap, grenslijnen en bediening (HMI); receptenlijst met editor per controllertype.
- **Samenstellingen** — Nieuw: naar-knop achter elk gebruikt onderdeel.
- **Producten** — Opgelost: drive-serienummer bij meer printen; node-adressen veilig schrijven (agent 1.20).

## 20-10-2026

- **Algemeen** — Nieuw: welkomstscherm voor de hal.
- **Bestellingen** — Nieuw: werkorder zoeken in het bestelformulier.
- **MDE Agent** — Nieuw: recepten met procesdata, uitrol vanaf Z: (agent 1.19).

## 19-10-2026

- **Vragen aan AI** — Nieuw: vragen stellen over projecten, uren, bestellingen, voorraad en producten, als gesprek, met grafieken (via Amazon Bedrock); Financiën-vragen alleen voor Financial en Directie.
- **Factuur-inbox** — Nieuw: invoice@ en bonnetjes komen binnen en worden meteen uitgelezen, ook gescande PDF's; IBAN/BIC van de factuur aangevuld.
- **Bestellingen** — Nieuw: regels en leverancier uit een screenshot of PDF halen; stuksprijs in euro; Plakken in het menu Importeren.
- **Pakbonnen** — Nieuw: pakbonnen in de app.
- **Nacalculatie** — Nieuw: overgezet uit Access.
- **Uitgaande facturen** — Nieuw: werkorder per factuur; blok Analyse in Financiën.
- **Tarieven** — Nieuw: tarieven berekenen als eigen scherm.
- **Voorraad** — Nieuw: voorraadstand per datum (met Excel).
- **Artikelen** — Nieuw: tabbladen Leveranciers en Voorraad/Bestellen.
- **Producten** — Nieuw: todo-punten per exemplaar en een Todo-overzicht.
- **Algemeen** — Opgelost: een veld opslaan botste niet meer met het kiezen van een ander record; zoekvakken met een lijst werken als keuzelijst.

## 16-10-2026

- **Bestellingen** — Nieuw: nieuwe bestelling in een venster, plakken uit het klembord, standaardwaarden per leverancier, Volgende en goedkeuren, mail aan de leverancier, materiaal inboeken.
- **Bestellingen** — Nieuw: oude bestellingen opruimen.

## 15-10-2026

- **Activity board** — Nieuw: problemen op prioriteit en activiteiten op een kanbanbord.
- **Snelbalk** — Nieuw: tien eigen snelkoppelingen bovenin, met icoon of plaatje.
- **Werkplekken** — Nieuw: gedeelde pc's zonder Google-account met "wie werkt er"; Mail, Agenda, Financiën en Werknemers dicht op een gedeelde pc.
- **Producten** — Nieuw: digitale IO live bedienen; historie van een exemplaar opschonen (Directie).
- **Gebouwbeheer** — Verbeterd: vensters in het midden, Sonos afspelen en pauzeren.

## 14-10-2026

- **Producten** — Nieuw: testrecepten per controllertype met live meekijken; seriële monitor voor de ESP32; serienummer en EEPROM van eigen MDE-prints schrijven; firmware via FoE.

## 13-10-2026

- **Financiën** — Nieuw: uit Access overgezet: uitgaande facturen, vaste lasten, liquiditeitsoverzicht, betalingen klaarzetten, bankrekeningen; bankafschriften elk uur van de Rabobank.
- **Verkoop** — Nieuw: offertes en PO klant overgezet uit Access.
- **Artikelen** — Nieuw: foto plakken, merkkiezer en nieuwe groepen; samenstellingen overgezet uit Access.
- **Voorraad** — Nieuw: lokatiestructuur, dragers en artikelvoorraad overgezet uit Access.
- **Relaties** — Nieuw: bezoekverslagen (contactmomenten vastleggen).
- **Producten** — Nieuw: half-fabricaten, producten, drivetypen; eigen EtherCAT-slaves uitlezen, testen en firmware laden.
- **Beheer** — Nieuw: Computers (vervangt het laptopregister), Filestore en Labelprinter.
- **Gebouwbeheer** — Nieuw: Sonos-volume; opent als venster boven het huidige scherm.
- **Algemeen** — Opgelost: de app opende niet op een iPhone; eigen bevestigingsvensters.

## 13-9-2026

- **Algemeen** — Nieuw: eerste versie van de app, met onder meer Uren invoer, Werknemers, Relaties, Projecten, Artikelen, Bestellingen, Orderbatch en scannen met de telefoon, Producten en maakdelen, Planning, Facturen, Banktransacties, Agenda, Mail, 3D-viewer, Dymo-labels en Gebouwbeheer (camera's, verlichting, zonwering, alarm, compressor).
