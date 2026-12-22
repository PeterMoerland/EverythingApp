# EverythingApp (MDE Automation) — projectgeheugen voor Claude Code

Blazor Server (.NET 8) bedrijfsapp van MDE Automation, migratie van een Access/VBA-app. Nederlandstalig:
code-commentaar, UI-teksten, commits en antwoorden in het Nederlands. Engelse termen alleen waar ze
naar externe tools verwijzen (MotionLab-registernamen, EtherCAT-begrippen).

## Omgeving
- Project: deze map (`EverythingApp.csproj`). Zelfde map via `C:\ClaudeCoworkShare\…` op de server 172.16.1.13.
- Draait als Windows-service **MDEApp** op http://172.16.1.13:5010, via Caddy op https://everything.mde-automation.nl/mde/.
  Publiceren gebeurt met het bestaande publiceerscript op de server (stopt de service, `dotnet publish`, start weer;
  bij een buildfout blijft de oude versie staan).
- Database: MariaDB op NAS 172.16.1.4, **tabelnamen zijn hoofdlettergevoelig**. Schema-uitbreidingen staan als
  `*_MariaDB.sql`-scripts in de projectmap; de app controleert kolommen tolerant via `information_schema`
  (zie bv. `HeeftStappenAsync` in `Services/IProductRepository.cs`) zodat een script later gedraaid mag worden.
- Filestore: `\\172.16.1.4\data\Filestore` (artikelfoto's in `…\Artikelen`).
- `appsettings.json` bevat geheimen (DB-wachtwoord, API-sleutels, agenttoken, FTP) en staat buiten Git.
  **Nooit** geheimen in chat, commits of logs herhalen; nieuwe instellingen ook in `appsettings.voorbeeld.json`.

## Structuur
- `Components/Pages/*.razor` — schermen (Producten.razor is het grootste: producttypen, exemplaren, tabs).
- `Components/ExemplaarWerk.razor` — de werkplekcomponent (uitlezen, programmeren, testen, encoder, OD-venster);
  gebruikt in Producten (tab "Programmeren en testen") en TestPcb.
- `Services/I*Repository.cs` — interface + `Geen…` (null-implementatie) + `MySql…` in één bestand.
- `Models/` — records/klassen (bv. `Product.cs`: ProductStap, ProductTechniek, AttribuutBronnen).
- `wwwroot/app.css` — één stylesheet; na elke CSS-wijziging het versienummer in `Components/App.razor`
  (`app.css?v=NNN`) ophogen, anders ziet de browser het niet.
- `MdeAgent/` — de **MDE Werkplek-agent** (Python, apart gebouwd; zie onder). Uitgesloten van de .NET-build via
  `<Compile/Content Remove="MdeAgent\**" />` in het csproj.

## Razor-valkuilen (kosten al meerdere builds)
- Geen dubbele aanhalingstekens binnen een attribuutexpressie: `@onclick="() => Doe("x")"` breekt.
  Gebruik een helpermethode (`Doe1()`), of een veld.
- `<text …>` met attributen mag niet in een RenderFragment in `@code`, en de letterlijke tekenreeks van die
  SVG-tag mag zelfs niet in een C#-string in `@code` staan. SVG-tekst via de helper `SvgTekst(...)`
  (bouwt de tag uit stukjes).
- Patroonvariabelen uit `@if (x is { } y)` lekken naar de omliggende scope: unieke namen gebruiken.
- Een `string.Replace`/anchor-gebaseerde bulkwijziging kan stil mislukken als de omgeving verschoven is —
  na scripted edits altijd `grep` dat het resultaat er staat (zie de CSS-episode in de historie).
- Bestanden zijn UTF-8 zonder BOM. **Niet** `Get-Content`/`Set-Content` van PowerShell 5.1 gebruiken
  voor scripted edits: die leest zonder BOM als ANSI en verminkt dan alle tekens als ⚠ en é. Gebruik
  `[IO.File]::ReadAllText/WriteAllText` met `UTF8Encoding($false)`, of de Edit-tool.
- **Links nooit met `/` laten beginnen**: de app draait in productie onder `/mde/` (base href). `href="/relaties?id=1"`
  of `Nav.NavigateTo("/financien/...")` gaat naar de hoofdmap van de server (niemandsland). Altijd relatief:
  `href="relaties?id=1"`, `Nav.NavigateTo("financien/...")` (melding gebruiker 10-11-2026; 10 plekken hersteld).
- JS-interop en SignalR: lange taken niet synchroon; `MaximumReceiveMessageSize` is 8 MB; interop met
  CancellationToken.
- **Typen op een trage verbinding (14-12-2026, melding Gerard).** Een veld met `value="@x"` en `@oninput` krijgt van de
  server de tekst terug zoals die hem toen kende; op een trage verbinding zette dat de tekst terug en vielen er letters weg
  (nagespeeld op het Activity board). `wwwroot/typwacht.js` houdt zo'n oud antwoord tegen: een tekst die precies
  een eerdere typstand van het veld met de cursor is. Naspelen: in de browser `WebSocket.prototype.send` 400 ms vertragen.
  Of `@bind` met `@bind:event="oninput"` er zonder die hulp tegen kan, is niet getoetst.

## Werkplek-agent (MdeAgent/)
- Python 3.12, PyInstaller + Inno Setup. Bouwen: `MdeAgent\bouw.bat` (kopieert bron naar `D:\MdeAgent`,
  venv, controle, `build.ps1`, installer in `uitvoer\`). Installeren op een werkplek-pc: `installeer.bat`
  (token = `Productie:AgentToken` uit appsettings; per pc gelijk). Versie in `mde_agent/__init__.py` ophogen bij
  elke wijziging; de app controleert `/health`.
- **Voor iedereen op Z:** (20-10-2026) `MdeAgent\publiceer-z.bat` zet installeer.bat, LEESMIJ.txt en de nieuwste
  installer in `\\172.16.1.4\data\software\MDE Apps\MDE Agent` (oudere installers daar naar `uitvoer\oud`, niet
  gewist); waarschuwt als de installer ouder is dan `VERSIE` in de bron (eerst bouw.bat). Test met `MDE_DOEL=<map>`.
  `installeer.bat` vraagt op een nieuwe pc (nog geen `%ProgramData%\MDE\Agent\agent.json`) om het token (verborgen
  invoer), `installeer.bat /token` vraagt het opnieuw; het token staat bewust niet op de share en wordt aan het eind
  maar half getoond. Let op: zonder token maakt de agent zelf een willekeurig token, dat de app niet kent.
  **Sinds 10-11-2026 vraagt installeer.bat altijd** (melding collega: geen vraag, want agent.json bestond al met zo'n
  zelfverzonnen token): bij bijwerken toont hij de eerste 4 tekens en houdt Enter het huidige token; op een nieuwe pc
  (`NIEUW`, geen agent.json vóór de installatie) mag leeg niet "houden" betekenen. Droog getest met een nepagent
  (scratchpad `battest`). Uitrollen = `publiceer-z.bat` (zet installeer.bat en LEESMIJ op de share; de download in
  Tools ▸ MDE Agent pakt hem dan vanzelf). De losse installer (.exe, knop in de versiemelding) vraagt nog steeds niet
  als er al een token staat.
- **Installeren vanuit de app** (10-11-2026, wens gebruiker): Tools ▸ MDE Agent (`/tools/mde-agent`,
  `Components/Pages/AgentInstalleren.razor`; onder Tools omdat Productie pas verschijnt als er al een agent draait).
  Geen apart recht (net als Test PCB). Bovenaan de stand van deze pc: versie (bijgewerkt/verouderd), token (`/adapters`
  met token: 401 = `installeer.bat /token`; `WerkplekAgent.TokenKloptAsync`), Npcap (reden van `drives.uitlezen` in
  `/health`, `WerkplekAgent.Taken`) en andere taken die niet kunnen. Download `/tools/mde-agent/download`
  (`AgentUitgave.ZipAsync`): `MdeAgent-<versie>\installeer.bat`, LEESMIJ.txt, mde-root.crt en `uitvoer\<installer>`
  (zelfde opbouw als de share, installer ongecomprimeerd), eenmaal ingepakt in `%TEMP%\mde-agent-download` tot er iets
  nieuwers op de share staat. Token zit er bewust niet in. De versiemelding in Test PCB linkt naar de pagina. Lokaal: zip
  gecontroleerd (84 MB, 3 s); de stand met een echte agent en `installeer.bat` vanuit een uitgepakte zip niet getest.
- **Certificaat van de server** (20-10-2026): de app draait met de eigen CA van Caddy ("Caddy Local Authority - 2026
  ECC Root", mde-root.crt). De agent is een service (systeemaccount) en vertrouwt alleen wat voor de COMPUTER
  (LocalMachine\Root) is geinstalleerd; een dubbelklik zet het alleen bij de gebruiker → firmware ophalen faalde met
  CERTIFICATE_VERIFY_FAILED op een werkstation. `publiceer-z.bat` zet mde-root.crt (uit de store van deze pc) op de
  share, `installeer.bat` voegt het toe met `certutil -addstore Root`. Agent 1.18.1 meldt dit direct en duidelijk
  (`_hulp.haal_firmware`) in plaats van vier keer opnieuw te proberen.
- **Npcap** (20-10-2026): de installers bevatten Npcap NIET (er stond nooit een `npcap-*.exe` naast installer.iss,
  ook niet in D:\MdeAgent); op de eigen pc stond het los. Een nieuw werkstation kan dan wel USB (ESP32) maar geen
  EtherCAT (RZ-print, Everest). Agent 1.18.2: `drives.npcap_aanwezig()` (zelfde controle als installer.iss:
  System32\Npcap\wpcap.dll of System32\wpcap.dll); `/health` en Automatisch uitlezen melden dan "Npcap ontbreekt"
  i.p.v. "geen drives", en noemen bij geen antwoord welke adapters zijn geprobeerd. Npcap meeleveren = de installer
  van npcap.com naast installer.iss zetten vóór bouw.bat (let op de Npcap-licentie bij verspreiden).
- OpenBLAS op 1 thread (`OPENBLAS_NUM_THREADS=1` in bouw.bat/build.ps1/start.py): anders sterven PyInstallers
  kindprocessen op pc's met veel kernen of een krap wisselbestand. `numpy.f2py` NIET uitsluiten.
- Taken staan in `mde_agent/taken/` en worden geregistreerd in `taken/__init__.py` (`ALLE`). Patroon:
  `NAAM`, `OMSCHRIJVING`, `beschikbaar(inst)`, `voer_uit(job, inst, parameters)`; `job.log/voortgang/klaar/mislukt`;
  `job.resultaat` mag tussentijds gezet worden met `"live": True` voor live-weergave in de app
  (`VoerTaakUit(..., live: handler)` in ExemplaarWerk). `job.stop_gevraagd` = Stop-knop.
- **Teller communicatiefouten** (agent 1.22.0, 26-10-2026, wens gebruiker): `_ingenia.sdo()` (4 pogingen, alleen bij
  "working counter"/"wkc"/"timeout", pauze 0,08·n s) telt via `jobs.tel_comm` elke herhaling en elke actie die na alle
  pogingen mislukt, bij de lopende job (`Job.comm`: herhaald, mislukt, perDrive op servo-alias, laatste) en sinds de start
  van de agent (`COMM_SINDS_START`, in `/health` als `comm`). Aan het eind van een job een logregel "Communicatie met de
  drives: …" als er iets was. De ~37 rechtstreekse ingeniamotion-aanroepen in de drivetaken (registers, posities,
  move_to_position, motor_disable) lopen nu ook via `sdo()` (dus ook 3 retries; allemaal idempotent). De app
  (`ExemplaarWerk.CommTekst`) zet het achter de uitslag van de taak en schrijft bij klaar een neutrale historieregel, bij
  mislukt in de bestaande regel. Droog getest met een nepfunctie (scratchpad `comm_toets.py`); niet met een echte drive.
- **Slave-identiteit = fabrikantcode + productcode** (okt 2026, `DriveTypen_Vendor_MariaDB.sql`: kolom `VendorID`,
  uniek op het paar). `ZoekTypeOpCodeAsync(code, vendor)`: eerst het paar, dan een type zonder vastgelegde
  fabrikantcode (alleen code); een ander vendor telt nooit. Test PCB meldt "fabrikantcode 0x… nog niet
  vastgelegd" zolang het veld bij Controllertypen leeg is (Ingenia bewust leeg gelaten: invullen na de eerste
  scan). Bekend: MDE 0x000010E3 (EtherCAT-partner), ZeroErr 0x5A65726F. De agent gaf `vendor_id` al door.
- **MDE-profiel** (`taken/mde.py`, protocol `mde` in `DriveProtocol`, agent 1.12.0): eigen slaves (vendor
  0x10E3) alleen via standaardobjecten (0x1008/0x1009/0x100A/0x1018), control/status 0x7000/0x6000, SDO's en
  FoE (`mde.firmware`: INIT→BOOT, `foe_write`, terug, 0x100A teruglezen; bestandsnaam = naam in de filestore).
  `drives.uitlezen` slaat bij vendor 0x10E3 de Ingenia-registers over. `mde.test` voert een recept uit: lijst
  stappen met bouwstenen identiteit / lees / schrijf / wacht / beweging / doorgeefluik (zie moduledocstring).
  **Aanname** 0x8000: sub 1 MotorId en 2 RegisterAddress schrijven, dan 3 Value en 4 Status lezen (0 = goed);
  bits van 0x7000/0x6000 komen per recept (`controlword: {index, aan, uit}`). Beweging gaat via SDO op de
  PDO-objecten (0x7010 → 0x6010); werkt dat niet in PREOP, dan moet er een cyclische PDO-uitwisseling bij.
  `DriveProtocol.ViaSdo` = coe + mde (JSON-parametersets, Objecten…); `IsErob` alleen coe (hoek/positie).
  In Test PCB: knop 🪪 Identiteit bij een MDE-positie. **Niet getest tegen een echte slave.**
- **Testrecepten per type** (`DriveRecepten_MariaDB.sql`, model `DriveRecept`, `IDriveRepository.*Recept*`):
  Controllertypen toont bij een type met protocol coe/mde de recepten (naam, volgorde, verplicht, stappen als
  JSON in een tekstvak; `DriveRecept.Controleer` weigert ongeldige JSON of onbekende bouwstenen; "+ Voorbeeld-
  recept" zet `DriveRecept.Voorbeeld` neer). Test PCB voegt per slave × recept een test toe met code
  `recept:<id>:<positie>` (`_recepten`, `ReceptVan`, `StartRecept` → `mde.test`), uitslag in de historie met per
  stap ✓/✗ in het logboek. Zonder de tabel werkt Test PCB gewoon zonder recepten (`GetReceptenVoorTypenAsync`
  vangt "doesn't exist"). Het script zet de recepten "Identiteit" en "Vacuüm en blaas" op de Swivel.
- **Live meekijken** (agent 1.12.0): bouwsteen `monitor` (objecten) in een recept → de werker leest die elke
  0,2 s (tijdens wacht/beweging en na elke stap) en print `{"live": {"t", "waarden"}}`; `coe._draai` zet dat in
  `job.resultaat` met `live: True`, en `VoerTaakUit(..., live: MdeLive)` tekent in het testvenster een
  waardentabel plus `SporenGrafiek` (max. 4 objecten). Taak `mde.monitor` doet hetzelfde los (knop 📈 Meekijken
  bij een MDE-positie, objectenlijst als JSON, Stop = klaar). Eén taak tegelijk bij de agent: schakelen tijdens
  het meekijken gaat dus via het recept, niet los. Rooktest zonder hardware: scratchpad `mdetoets.py` (nepslave).
  Bouwstenen erbij op verzoek: `pauze` (= wacht), `wacht_tot` (index/sub/type + gelijk/min/max, timeout: wachten
  tot een waarde een grens haalt) en `herhaal` (keer, stappen [ … ]; genest, stapnummers "3.1"); `_voer_stappen`
  is de recursieve uitvoerder, `DriveRecept.Controleer` valideert genest. `"stoppen": false` op een stap of blok
  laat het recept doorlopen; de einduitslag is dan toch MISLUKT als er iets fout ging.
- **Chip programmeren beperkt tot het halffabricaat** (14-10-2026, op verzoek): `ChipFirmwares` toont alleen
  firmware van de typen op de posities van dit product met het gekozen chip-protocol **of protocol mde** (een
  M-Pede-print krijgt de eerste firmware via USB en daarna via FoE: hetzelfde bestand, hetzelfde type; geen apart
  ESP32-type of extra positie nodig). Terugval op alle typen alleen als geen enkele positie een type heeft.
  `ChipCodeVanType` geeft bij een MDE-type "" (agent herkent de chip zelf). Na een USB-flash van MDE-firmware
  wordt ook `drive:<positie>:firmware` gezet, zoals bij FoE.
- **Seriële monitor** (agent 1.13.0, `taken/serieel.py`, taak `serieel.monitor`): uitvoer van de ESP32 via de
  USB-UART als logregels van de job (poort zoals esp32.flashen, baud, seconden, reset via DTR/RTS zoals esptool
  default_reset; zonder reset DTR/RTS laag laten, anders blijft de ESP32 in reset). Tekst sturen: nieuw
  `POST /jobs/<id>/invoer` {"tekst"} → `Job.stuur`/`lees_invoer`. **Debug-gereedschap, niet in het joblog**
  (wens gebruiker, agent 1.13.1): de regels gaan in `Job.uitvoer_toevoegen` en de app haalt ze met
  `GET /jobs/<id>/uitvoer?vanaf=n`; eigen terminalvenster in Test PCB (`_serOpen`, `StartSerieel` pollt zelf,
  zoals het encodervenster; `mdeConsole.onder` scrolt mee). Eén taak tegelijk: tijdens de monitor kan esptool de
  poort niet gebruiken. **Fout gevonden**: `StartTest` controleerde eerst of de code in `_testen` stond, waardoor
  Meekijken (code `monitor:n`) en de eerste seriële monitor niets deden; de monitor-afhandeling staat nu ervoor.
  Eerste echte test (14-10-2026, Swivel): werkt; de opstartregels van de ESP32-S3 lieten een kapotte firmware
  zien (SHA-256-fout + watchdog-lus) die daarna via VS Code opnieuw is geflasht. Regels in het venster zijn
  blok-elementen (`.prod-console .regel`), anders plakt gekopieerde tekst aan elkaar; de agent (1.13.2) neemt
  \r\n, \n én een losse \r als regeleinde, ook als \r\n over twee leesbeurten valt (`serieeltoets.py`).
- **Eerste echte FoE-test op de Swivel (14-10-2026)**: de slave gaat niet naar BOOT (blijft INIT, AL-status
  0x0000 = geen fout, dus de firmware doet de overgang gewoon niet) en 0x1008/0x100A gaven niets terug. Agent
  1.12.1: lukt BOOT niet, dan FoE via de gewone mailbox in PRE-OP proberen; foutmeldingen noemen de toestand en
  de AL-statuscode in woorden (`_toestand`, `_al_status`). Blijft het mislukken, dan moet de slave-firmware
  bootstrap + FoE aanzetten (SSC: BOOTSTRAPMODE_SUPPORTED, FOE_SUPPORTED) of FoE in PRE-OP toestaan.
  **Vervolg (14-10-2026, na nieuwe firmware)**: TwinCAT krijgt de Swivel wél in BOOT, onze INIT→BOOT niet
  (seriële monitor: PRE-OP→INIT, daarna niets). Verschil met TwinCAT/SOEM-`firm_update`: die zetten in INIT
  eerst de bootstrap-mailbox uit de SII (woord 0x14/0x16) in SM0/SM1 en vragen dan BOOT. Agent 1.13.3 doet dat
  ook (`_bootstrap_mailbox`: `eeprom_read(SiiOffset.BOOT_RX_MBX/BOOT_TX_MBX)` + `amend_mbx('out'/'in')`),
  wacht 10 s op BOOT en logt bij mislukken de ESC-registers 0x0120/0x0130/0x0134 (`_esc_registers`).
  Test met 1.13.3: AL control stond op 0x0012 (PRE-OP + error-ack) terwijl wij BOOT vroegen → een tweede master
  (TwinCAT nog aan de bus) schrijft het register. Agent 1.13.4 weigert dan ("andere master") in plaats van FoE
  in PRE-OP te proberen. Ook gerepareerd: "slave terug" eiste een gevulde 0x100A (de Swivel-firmware vult die
  niet); nu telt dezelfde vendor/productcode op dezelfde positie, versie alleen gecontroleerd als hij gelezen is.
  De gebruiker is zeker dat TwinCAT er niet aan hing; de firmware-log van de Swivel toont PRE-OP → INIT (onze
  vraag kwam dus aan) → binnen een seconde weer PRE-OP. 0x0012 is wat SOEM's `config_init` schrijft, maar ook wat
  elke andere master/scanner schrijft (MotionLab3 op de rig-pc?). pysoem's `amend_mbx` wist en herschrijft alleen
  SM0/SM1 (bron op GitHub nagekeken), geen toestandsvraag. Agent 1.13.5: `_vraag_toestand` logt per toestandsvraag
  de wkc, AL control meteen teruggelezen (en schrijft zo nodig nog eens met `_fpwr`, dat een WkcError geeft) en
  elke verandering van AL control/status/code tijdens het wachten (`boottoets.py` in de scratchpad toetst de drie
  gevallen). Daarmee is te zien óf de vraag aankomt en wie er daarna PRE-OP vraagt.
  **Opgelost (14-10-2026, 1.13.5):** de "tweede master" was SOEM zelf: `write_state` gaf wkc 0 (frame niet
  aangekomen), dus AL control hield de 0x0012 van `config_init`. De directe FPWR erachter landde; daarna INIT →
  bootstrap-mailbox → BOOT in één keer, FoE 358 kB in 37,6 s, slave na 2 s terug. Elke toestandsvraag blijft dus
  gecontroleerd en zo nodig herhaald.
- **Serienummer schrijven in eigen MDE-prints** (agent 1.14.0, `mde.serienummer`): sub-vinkje "Serienummer
  schrijven" onder EtherCAT (techniek `ecatsn`), knop 🔢 in de positierij van een MDE-slave. Het nummer = de cijfers
  uit het serienummer van het exemplaar; de agent zet het in de EEPROM van de ESC op SII-woord 0x0E/0x0F (vaste
  plek uit de standaard, buiten de CRC, blijft bij firmware-updates), in INIT, en leest terug. Staat er al een ander
  nummer, dan vraagt de app eerst of het overschreven mag. Uitlezen (`drives.py`) valt bij een MDE-slave met
  0x1018:4 = 0 terug op SII 0x0E. **De firmware moet SII 0x0E zelf in 0x1018:4 zetten**, anders meldt de CoE-kant
  0. Getoetst met een nep-EEPROM (`sntoets.py`), niet op de print.
- **Recepten op de echte Swivel (14-10-2026)**: stap identiteit slaagt, `lees` 0x6020 (druk, een PDO-object)
  mislukte met een lege fout. Agent 1.14.1: `fouttekst(e)` toont soort, SDO-abortcode in woorden en `desc` (pysoem
  geeft bij een mailbox-time-out een exceptie zonder tekst). Uitkomst: `WkcError, wkc 0` — ook 0x1008/0x100A gaven
  niets: de werker vroeg SDO's binnen 0,4 s na `config_init`, vóór de Swivel in PRE-OP zijn mailbox had geopend.
  Agent 1.14.2: identiteit/test/monitor vragen eerst PRE-OP via `_vraag_toestand`, en `drives.py` wacht bij een
  MDE-slave op PRE-OP voor het uitlezen (daarom stond firmware op "niet gelezen"). Blijkt daarna dat PDO-objecten
  niet via SDO gaan, dan moeten lees/beweging/monitor via procesdata (config_map, SAFE-OP) — nog niet gebouwd.
- **EEPROM vullen uit het ESI** (agent 1.15.0, `taken/sii.py` + `mde.eeprom`; sub-vinkje "EEPROM vullen uit
  ESI", techniek `ecateeprom`; knoppen 🧩 EEPROM vergelijken en 💾 EEPROM vullen… in de positierij). `sii.maak`
  bouwt de SII volgens ETG.1000.6/ETG.2010: ConfigData (PDI-control: 0x80 = SPI op de LAN9252-familie, 0x05 = SPI
  op ET1100), CRC-8, vendor/product/revisie/serienummer, bootstrap- en standaardmailbox, protocollen, grootte,
  categorieën Strings/General/FMMU/SyncM/TxPDO/RxPDO/End. Het node-adres (alias, woord 4) van een gevulde EEPROM
  blijft staan (zie ook "EEPROM volgens ETG.2010", agent 1.25.0). De werker leest eerst, logt per gebied wat verschilt, schrijft alleen afwijkende woorden in INIT en
  leest terug; een andere identiteit of een ander serienummer alleen na bevestiging. Daarna spanning uit/aan.
  Getoetst met het ESI van de M-Pede-WJ1 (444 bytes, `siitoets.py`) en een nep-EEPROM in zes gevallen
  (`eepromtoets.py`); **niet op de print**. Eerst "vergelijken" op een door TwinCAT geschreven EEPROM draaien om de
  omzetting te controleren. Productcode 0x00055955 moet 0x0000DA93 worden (fout van de firmwarebouwer): nieuw ESI,
  firmware 0x1018:2 en Controllertypen aanpassen, dan EEPROM vullen.
- **Meekijk-objecten uit het ESI** (14-10-2026): bij het openen van Meekijken leest `LaadMonitorUitEsi` het ESI
  van het type (actuele firmware eerst) en zet alle PDO-entries als vinkjes neer: TxPdo ("wat de print meldt")
  standaard aan, RxPdo ("wat hij krijgt") uit; opvulbits en onbekende types vallen weg, dubbele namen krijgen
  "(stand)"/"(doel)". De vinkjes schrijven het JSON-vak (`ZetMonitorJson`), dat inklapbaar blijft voor eigen
  objecten. Swivel: Status Word, Joint 1/2, Pressure / Control Word, Joint 1/2, Vacuum, Blowoff.
- **Parametersets optioneel** (14-10-2026, op verzoek): sub-vinkje "Parametersets laden" onder EtherCAT bij
  Producten ▸ Techniek. Omgekeerd opgeslagen als techniek `geenparams` (`ProductTechniek.GeenParameters`), zodat
  bestaande producten parametersets houden. Uit = in Test PCB geen keuze/knop/Vergelijken voor parameters en geen
  sectie Parametersets bij Techniek (behalve met Feetech). De aparte MDE-rij in Programmeren is weg: Objecten…
  en Meekijken… staan in de positierij; Identiteit (dubbel met Automatisch uitlezen en het recept) is vervallen.
  Geen SQL nodig: het vinkje is een regel in de bestaande tabel `ProductTechnieken`. Uit = ook de kolom
  Parameterset in de uitleescontrole weg. Basistest en IO-test (Ingenia: serienummers, 0x2602/0x2601) staan
  alleen nog bij een product met een Ingenia-positie (of zonder vastgelegde posities).
- **EtherCAT IO** (agent 1.16.0, 15-10-2026): taak `ecat.io` (`taken/ecat_io.py`, werker `--werker ecatio`). De agent
  is master met een procesdata-cyclus (2 ms, `timeBeginPeriod(1)`): alle slaves naar OP; digitale kanalen per slave
  uit de PDO-toewijzing via SDO (0x3020/0x6000/0x6100 in, 0x3220/0x6200/0x6300 uit; Omron GX: Sysmac-foutbyte
  0x2002:01). Opdrachten als JSON-regels via `POST /jobs/<id>/invoer` → stdin van de werker (uit per bit of masker,
  filter = Omron 0x3000, stop); live in job.resultaat (bij verandering, anders 2x/s). Stop = uitgangen 0, 20 cycli,
  INIT. Scherm Productie ▸ EtherCAT IO (`Components/Pages/EthercatIo.razor`): LED's voor ingangen, knoppen voor
  uitgangen, ingangsfilter bij Omron; GX-MD16xx toont 8+8 (PDO's hebben 16). Getest met een nagebootste pysoem
  (scratchpad `nep_gx.py`, cyclus ~2,0 ms, max ~2,6 ms) en een nep-agent voor het scherm; **werkt op een echte GX-MD1622** (gebruiker, 15-10-2026).
  Bedoeld als eerste stap naar de testrig (robot + GX in één keten, optie 1: agent als enige master).
- **Indeling Programmeren** (15-10-2026, op verzoek): eerst per positie de firmwarekeuze (en parameterset), dan
  het kader **USB** (chip programmeren, seriële monitor; ESP32 programmeren kiest de bovenaan gekozen firmware voor
  als die bij de chip hoort), dan het kader **EtherCAT** met per node een eigen kader (`prod-node`): Firmware laden,
  Parameters laden, Vergelijken/registers/encoder, EEPROM vergelijken, EEPROM vullen, Serienummer schrijven,
  Objecten, Monitoring achter elkaar; de eRob-hoekregel in hetzelfde node-kader. Alle knoppen van Test PCB (ook
  uitlezen, node-adressen en testen) staan achter elkaar, links, 9rem breed (eerst 12rem, op verzoek 25% smaller) en vast 2 regels hoog; icoon in `<span class="ico">` in een vaste kolom links, tekst ernaast;
  onder elkaar gaf bij meerdere nodes een te lange pagina. Meekijken heet nu **Monitoring**. Objecten en Monitoring zijn
  sub-vinkjes onder EtherCAT (`ecatobj`, `ecatmon`, opt-in zoals `ecatsn`; Objecten geldt ook voor de eRob-regel).
  De controletabel noemt de kolom Node.
- **ESP32: app-image nooit op 0x0** (agent 1.13.6, `esp32.soort_image`/`_juiste_offset`): een los ESP-IDF
  app-image (0xE9 + `esp_app_desc_t`-magic 0xABCD5432 op 0x20) op 0x0 overschrijft de bootloader; de ROM laadt de
  app dan als bootloader → "SHA-256 comparison failed" + TG0WDT-lus (twee keer gezien op de Swivel; het venster
  stond standaard op 0x0). De agent zet een app-image op 0x10000 en een samengevoegd image (0xAA50 op 0x8000) op
  0x0, en weigert "eerst flash wissen" met alleen een app-image. Beste route: `idf.py merge-bin` in de filestore.
  Eigen prints: M-Pede-WJ1 (Swivel, 0x00055955: 2 joints ±512, kleppen,
  druk), 6-voudige stappenmotorsturing, Display v2 (ESP32 flashen via USB + EtherCAT voor test/firmware),
  Gripper. Nog nodig van de gebruiker: bits van 0x7000/0x6000 en bevestiging van het 0x8000-protocol.
- Hardware: EtherCAT via pysoem (eigen werker-processen voor scans: `--werker drives|coe|alias`),
  Ingenia Summit (Everest/Capitan) via ingeniamotion (`_ingenia.py`: verbinding, STO-check `sto_vrij`,
  `motor_aan`, SDO-herhaling `sdo()` tegen EMI-haperingen, `uid_voor(idx)`), eRob (ZeroErr) via CoE-SDO's en
  via het eigen CAN-protocol (0x640+ID / 0x5C0+ID) met een GCAN USBCAN (`can_bus.py`, 32-bit DLL via
  `CanLuisteraar.exe`), ESP32 (esptool), STM32 (pyocd), Feetech-servo's (serieel).
- Testen voor drives: stroomlus (disturbance+monitoring), encodertest (interne generator, 1 cyclus = 1 omw),
  phasing, motiontest, dual motion (twee aliassen op één MotionController), IO-test (bruggen uitgang→ingang),
  EtherCAT node-adressen (EEPROM woord 4 + CRC-8 in woord 7), encoder-live (wijzerplaat, BiSS full frame).
- Bekende hardwarefeiten: Mosrac 17BM BiSS-C = 15 MT + 17 ST + E + W + CRC6 (40 bits), Summit-register
  0x204B is U32 → bovenste MT-bits vallen af; positie bij omgekeerde polariteit = 2³¹ − telling (Ingenia);
  31-bit positiebereik zonder teken; positie-offset = 0x2438; alle testen rekenen overloop-veilig (`_verschil`).

## Werkafspraken
- Geen bestanden verwijderen via tooling (markeer als "NIET IN GEBRUIK"); geen `C:\Windows\System32` als
  safe.directory; web alleen via de normale fetch/search-tools.
- Eerst uitleggen wat je gaat bouwen bij grotere of gevaarlijke dingen (bewegende assen, schrijven in drives);
  bij hardwarestappen altijd: motoren uit in `finally`, registers terugzetten, STO-check vooraf.
- Na het bouwen: zeg welke stappen bij de gebruiker liggen (publiceren, agent bouwen/installeren, SQL draaien).
- Historie-regels in de app noemen concreet wát faalde (drive/uitgang/register), niet alleen een telling.
- **`CHANGELOG.md` bijwerken bij elke commit** (afspraak 11-11-2026), in dezelfde commit: onder `## d-M-yyyy` van de
  commitdatum (kop bovenaan erbij als die er nog niet is) een regel `- **Onderdeel** — Nieuw|Verbeterd|Opgelost: tekst`,
  in gebruikerstaal voor collega's, met "(verzoek van Naam)" als een collega erom vroeg. Technisch onderhoud (build,
  CLAUDE.md, scripts) hoort er niet in. De app toont het bestand op `/nieuw` (Wat is er nieuw).

## Voorraad van exemplaren: gereed = in de bak (21-12-2026, besluit Peter)

Besluit: een halffabricaat (of robot) krijgt aan het eind van de productie een serienummer en gaat dan de bak in; het aantal zit
in het artikel (VoorraadMutaties), Producten weet welke serienummers. Vaste plek per type, bij gereed melden aan te passen.
Vóór 21-12 stond er op geen enkel artikel van een producttype een voorraadmutatie. Script **`ExemplaarVoorraad_MariaDB.sql`**:
`ProductNameExtra.VoorraadLocationID`, tabel `ProductVoorraad` (een rij = dit exemplaar telt nu mee: artikel, plek, mutatie),
VoorraadMutatieEvent "Productie" (PRODUCTIE).
- `Services/ExemplaarVoorraad.cs` `BijwerkenAsync(productId, door, plek?)`: hoort op voorraad = niet gewist, geen ouder, status OK
  (of naam bevat Productie:GereedStatus), niet GELEVERD; vergelijkt met ProductVoorraad en boekt alleen het verschil (+1 op gekozen
  of vaste plek, status 1 Nieuw; -1 op de plek waar hij stond). Idempotent: elke route roept hem gewoon aan.
- Aangeroepen in: OpbouwLijst (ZetGereed met de gekozen plek; terugzetten uit gereed; regel "→ voorraad: plek [Andere plek]"
  met LokatieKiezer), SamenstellingKiezer (Koppel/Ontkoppel), Producten.razor (groepsstatus, statusveld, wissen, terugzetten),
  PakbonLevering (exemplaren op Geleverd → -1 op hun plek, en dan géén aparte artikel-uitboeking; terugdraaien → weer op voorraad).
- Pakbon-keuze serienummers: ook exemplaren die in ProductVoorraad staan, ongeacht hun klant.
- Productieplanning: Vrij/Op voorraad = voorraad van het artikel op plekken van MPR (`LokatieBoom.Bv`); typen zonder artikel tellen
  zoals voorheen (exemplaren zonder klant). Typenblok: vaste plek (LokatieKiezer) en **Voorraad bijwerken** (`BijwerkenTypeAsync`,
  beginstand) — alleen exemplaren zonder klant of met een eigen BV als klant (34 MPR-1 van Viscon staan op Product gereed maar
  zijn al geleverd). Telling 21-12 (alleen lezen): CA1 19, DISP 16, RZ 12, MPR-1 1. PS1 heeft geen artikel.
- **Niet getest**: alleen gebouwd; script nog niet gedraaid.

## Orders tussen MDE en MPR, stap 3: productieplanning (21-12-2026)

Voorstel als Claude Doc (https://claude.ai/artifact/9fQ97KbpUQBExT5Xm7rvVt). Besluiten Peter: per serie, op het planbord,
doorlooptijd per type, halffabricaten mee plannen. Niet gekozen (zelf ingevuld): gewenste voorraad = getallen in het scherm;
rechten = kijken iedereen, plannen met `Ik.MagPlannen` (recht Planner of Directie, zoals het planbord).
Script **`Productieplanning_MariaDB.sql`**: `Productieorders` (Nummer PR-jjjj-nnn, ProductNameID, BvID, Aantal, StartOp, KlaarOp,
Status gepland/gestart/klaar/vervallen, OuderID, PlanbordRijID), `ProductieorderRegels` (VerkoopOrderRegelID, Aantal),
`Producten.ProductieorderID`, `ProductNameExtra.GewensteVoorraad/DoorlooptijdDagen/DagenPerStuk` (upsert; de Toon-kolommen
hebben defaults). `Services/Productieplanning.cs`, scherm `Components/Pages/ProductieplanningPagina.razor`
(`/producten/productieplanning`, menu Producten ▸ Overzichten).
- **Vraag**: VO-regels open, niet geannuleerd, herkomst voorraad, BV = MPR (Relations.Afkorting 'MPR'), artikel → type via
  ProductNameExtra.ArtikelID; min geleverd (pakbonnen) en min gedekt (ProductieorderRegels van niet-vervallen orders).
- **Voorstellen**: per type eerst vrij (exemplaren zonder klant, regel van de pakbon, niet van een lopende productieorder) +
  lopende voorraadorders (zonder regels en zonder ouder) toewijzen aan de regels op datum; rest = voorstel per regel; daarna
  tekort t.o.v. GewensteVoorraad. Start = uiterlijk min doorlooptijd (werkdagen; standaard 10); voor vandaag = te laat.
- **Maken**: order + regels + planbordrij (groep "Productie MPR" bovenaan, aangemaakt als hij ontbreekt) + balk "To Do"
  8:00–17:00; halffabricaten via ProductSamenstelling recursief (max 4 niveaus), wat niet uit het overschot boven de gewenste
  voorraad komt (overschot binnen één ronde afgeboekt, niet gereserveerd tussen rondes), klaar een werkdag voor de start van de ouder.
- **Planbord**: `OrdersAsync` neemt eerst de eerste balk van elke rij over als start/klaar (`NeemPlanbordOverAsync`).
- **Starten**: `NieuweProductenAsync`, daarna rechtstreeks KlantID (klant van de regel, anders leeg; de repo zet anders MDE),
  ProductieorderID en status PROD; historie. **Klaar**: alle exemplaren OK of GELEVERD (bij het laden). **Vervallen**: alleen
  gepland, met geplande kinderen; planbordrijen weg.
- **Te leveren**: kolom Productie (`DekkingAsync`).
- **Niet**: voortgang per opbouwfase (nu per productstatus); reservering van halffabricaten; capaciteit. **Niet getest**: alleen
  gebouwd; script nog niet gedraaid, lokaal geen aanmelding.

## Zoeken in bestelregels: pijltjes en blok met project en besteller (21-12-2026, wens Peter)

`Components/BestelZoekVenster.razor`: gekozen regel = index (`_gekozen`), toetsen op `.brz-lijst` (tabindex, `preventDefault`
op alle toetsen daar; Esc bubbelt naar het venster), pijl omlaag uit het zoekvak gaat de lijst in, pijl omhoog op de eerste
regel terug naar het zoekvak; `mdeInBeeld('#brz-r-n')` scrollt mee. Blok `.brz-detail` onderaan. `ZoekRegelsAsync` leest nu ook
werkorder (regel, anders bestelling), project, klant en besteller (`Orders.Created by`): extra velden in `BestelregelTreffer`.
Query met "FAPC" tegen de database gecontroleerd (alleen lezen); het scherm niet in de browser bekeken.

## Orders tussen MDE en MPR, stap 2: leveren (21-12-2026)

Voorstel als Claude Doc (https://claude.ai/artifact/E2DTVVj2co5CcEmHp8pHdu). Besluiten Peter: ontvangst zelf aftekenen (pakbon
al ingevuld), serienummers verplicht, inkoopfactuur vanzelf, nieuwe productstatus Geleverd, ook voor andere klanten. Te weinig
voorraad: niet gekozen door Peter; gebouwd als waarschuwen en toch leveren (voorraad MPR stond 19-12 nog leeg in de app).
Script **`PakbonLeveren_MariaDB.sql`**: `Pakbonnen.BvID`, tabellen `PakbonItemProducten` (met VorigeKlantID/VorigeStatusID) en
`PakbonItemVoorraad`, ProductStatus "Geleverd" (GELEVERD), `FacturenInkomend.VerkoopFactuurID`. Zonder script doet
`Services/PakbonLevering.cs` niets (`AanwezigAsync`); met `Pakbon:Geheugen` of `Verkoop:Geheugen` schrijft het niets.
- **Producttype van een regel** = `ProductNameExtra.ArtikelID` (19-12: 12 typen gekoppeld). Vrije exemplaren: niet gewist, geen
  ouder, status niet FAILED/GELEVERD, niet op een pakbon die niet gewist is, en KlantID leeg of gelijk aan de klant van de
  order (wens Peter 21-12-2026: alle 53 MPR-1-exemplaren hadden al een klant). `Producten.SerieNummer` is int.
- **Pakbon uit verkooporder** (`VerkoopAfhandeling.MaakPakbonAsync` geeft nu `(Id, Let)`; `Keuze.Exemplaren`): BvID op de pakbon,
  per regel `LeverRegelAsync`: exemplaren koppelen (KlantID, status Geleverd, historie "Geleverd aan … met PS-n") en bij herkomst
  voorraad uitboeken op de plek met de meeste voorraad bij de BV (`LokatieBoom.Bv`), event 3 PICKING, zonder aantalcontrole.
  Geen plek bij de BV = niet uitgeboekt, met waarschuwing. Verkooporders: serienummer-chips per regel, controle aantal = gekozen.
- **Pakbonnen.razor**: SN onder de regel; status naar 2 (Verzonden) = `MeldVerzondenAsync` (melding `onderweg` aan Orders.Created
  by, bel → `bestellingen/ontvangst?order=`); wissen = `TerugdraaienAsync` (vorige klant/status terug, tegenboeking).
  `PakbonPdfService`: afzender = Pakbonnen.BvID, serienummers per samengevoegde regel (sleutel artikelnummer + omschrijving).
- **Ontvangst.razor**: `?order=`; `OntvangstVoorstelAsync` = oudste MPR-pakbon (PS-n) voor deze PO zonder OrderItemsDelivered met
  dat pakbonnummer → pakbon en aantallen ingevuld; na aftekenen `NaOntvangstAsync` (historie + Producten.WorkorderID).
- **Factuur**: factuurtekst met "(SN …)" (`FactuurTekst(r, sn)`); `FactuurVersturenVenster.Afronden` → `InkoopfactuurAsync`:
  klant met Relations.Werkmaatschappij ≠ eigen BV → `FacturenInkomend` (Admin = klant-BV, Bedrijf = leverende BV, zelfde nummer,
  bedragen, PercentageDoorbelasten 1, VerkoopFactuurID, PDF StoreType 1) + `IFactuurRepository.KoppelAsync` per PO (bedrag uit de
  VO-regels op de factuur). Eén keer per verkoopfactuur.
- **Niet getest**: alleen gebouwd; script nog niet gedraaid, lokaal geen aanmelding. Geen keuze van de voorraadplek in het venster
  (altijd de plek met de meeste voorraad); de BTW van de inkoopfactuur volgt de verkoopfactuur (fiscale eenheid niet bekeken).

## Orders tussen MDE en MPR, stap 1 (19-12-2026)

Voorstel als Claude Doc ("Voorstel orders tussen MDE en MPR, stap 1", https://claude.ai/artifact/ENZonEXi3QfjxYRjNieNkK).
Besluiten Peter: vanzelf doorzetten bij Besteld; de rol Verkoop (bestaand recht `Werknemers.Verkoop`) zet de toegezegde datum en
MDE ziet hem meteen; interne prijs = prijsafspraak; na doorzetten alleen wijzigen via MPR; projecten van MDE blijven via PO klant.
Script **`VerkoopOrdersMpr_MariaDB.sql`** (alleen toevoegen): `VerkoopOrderRegels.GevraagdOp/ToegezegdOp/Herkomst/Geannuleerd/
OrderitemID`, `VerkoopOrders.InkoopOrderID`, tabel `VerkoopOrderDatums` (historie toezeggingen). Zonder het script werkt alles
zoals voorheen (`IVerkoopOrderRepository.MprAanwezigAsync`, pas onthouden als het waar is).
- **Doorzetten** (`Services/BvOrders.cs`): leverancier met `Relations.Werkmaatschappij` en niet de eigen BV → bij Volgende naar
  Wacht op levering (en bij de Directie-statusknop naar 4) maakt `DoorzettenAsync` een VO bij de leverancier-BV: klant = `Orders.BvID`,
  PO klant "PO-nnn", regels met MDE_ID → herkomst voorraad, zonder → dienst, gevraagd = `Agreed date of delivery`, prijs via
  `Prijsafspraken.PrijzenVoorKlantAsync` (melding noemt artikelen zonder afspraak). Eenmalig per PO (`VanInkoopAsync`). Melding
  `verkooporder` (bel → de VO) aan iedereen met het recht Verkoop (rechten zijn niet per BV; ook Michiel krijgt hem).
- **Slot in Bestellingen**: `_naarBv` (in `LaadFlow`), blok "Doorgezet naar … als VO-…", `OpSlot()` weigert `BewaarRegel`/`VerwijderRegel`.
  Kop en status blijven te wijzigen (annuleren van de hele PO wordt niet naar MPR doorgegeven).
- **MPR → MDE**: `ZetToegezegdAsync` schrijft historie en zet `Orderitems.Agreed date of delivery`; `BewaarRegelAsync` zet bij een
  regel met OrderitemID `Quantity ordered` (0 bij geannuleerd) en het totaal zoals `Orderregel.Bereken`. `MeldBestellerAsync`
  (melding `levertoezegging`, bel → de PO) aan `Orders.Created by`.
- **Verkooporders**: kolommen Gevraagd/Toegezegd/Herkomst (alleen met het script), te laat, "n× verschoven" (wolkje = historie),
  reden-venster bij verschuiven, ✕ = annuleren als de regel gekoppeld is (↺ terug), BV-filter in de lijst, wissen van een VO uit
  een PO geweigerd. `TeBestellen` alleen bij herkomst inkopen; `Levert` niet bij dienst. Orderbevestiging: leverdatum per regel
  zodra een regel een toegezegde datum heeft.
- **Te leveren** (`Components/Pages/TeLeveren.razor`, `/bestellingen/televeren`, menu Projecten, recht Verkoop): `TeLeverenAsync`.
- **Niet getest**: alleen gebouwd. Lokaal geen aanmelding, dus de schermen zijn niet in de browser bekeken; doorzetten,
  toezeggen en het slot niet tegen de database (script nog niet gedraaid). Productieplanning en bestelmomenten = stap 3 en 4.

## Inloggen dichtgezet, WorkshopFlow, bestelling annuleren (16-12-2026)
- **Domeincontrole bij Google-login** (melding Arie): `ctx.Fail` in `OnCreatingTicket` wordt door de OAuth-handler genegeerd.
  De controle zit nu in `OnTicketReceived` in `Program.cs`: verkeerd domein = redirect naar `/geen-toegang` + `HandleResponse()`
  (ook daar werkt `Fail` niet). **Niet met een echte Google-login getest** (kan lokaal niet).
- **`Ik.ZonderLogin`** (`HuidigeGebruiker`): er is helemaal niet aangemeld (login uit, lokaal testen). De uitzonderingen
  "zonder rechten toch mogen" hangen daar nu aan in plaats van aan `!Gekoppeld`; een aangemeld account zonder werknemer kreeg
  ze eerst ook (Instellingen, voorraad corrigeren, dragers, Fusion, Engineering, ...). Gebruik `!Ik.Gekoppeld` nooit om iets toe te staan.
- **WorkshopFlow** (app van Arie, `T:\WorkshopFlow`, Blazor Server, service WorkshopFlow op poort 5200, eigen SQLite, leest de
  MDE-database): via Caddy op `/MDE/workshopflow/` en op `workshop.mde-automation.nl` (certificaat daar nog niet rond op 16-12).
  De `Caddyfile` in deze map is bijgewerkt naar wat op de server staat: Let's Encrypt via DirectAdmin-DNS (snippet `certificaat`),
  niet meer `tls internal`. Poort 5200 staat dicht in de firewall; alleen via Caddy.
- **Menu: link naar buiten de app**: `MenuModule.Extern` (Url begint met http) opent in een nieuw tabblad (`MainLayout`); Tools ▸ Workshop.
- **Bestellingen**: de lampjes Aanmaken en Cancel zijn voor iedereen klikbaar (`MagNaar`), de rest alleen Directie. Bij andermans
  bestelling een melding aan de besteller en een regel in de opmerkingen (`MeldStatusTerug`). Het klikken is niet getest (schrijft).
- JLC3DP orders: plaatje via de omschrijving van de PO-regel als het bestand geen MDE-nummer heeft (`PoMatch.ArtikelBij`).

## Creditcards als rekening (11-11-2026)

Wens gebruiker: creditcards net zo behandelen als rekeningen (koppelen aan facturen, grootboek). Transacties hangen aan een
rekening via `banktransacties.Rekening` = `Bankrekeningen.Rekeningnummer`; dat blijft de sleutel, dus nummers blijven uniek.
- `Bankrekeningen_Creditcard_MariaDB.sql` (**zelf draaien**): `Soort` (0 bank, 1 creditcard) en `AfgerekendVia` (IBAN van
  de maandafrekening, mag bij meerdere kaarten gelijk). `IBankRepository.SoortKolomAsync` (alleen "ja" gecachet);
  zonder kolommen kan alleen een IBAN en zegt Bankrekeningen dat het script nodig is.
- Bankrekeningen: kolommen Soort en Afgerekend via; nummer = IBAN (bank) of 4-19 cijfers (creditcard, `NummerKlopt`).
- Import (`ImporteerAsync` stuurt door naar `ImporteerCreditcardAsync` als de kop "Creditcard Nummer" heeft; **vóór** de
  IBAN-kopcontrole, anders kwamen kaartregels op de betaalrekening uit "Tegenrekening IBAN"). Rabo BusinessCard-export
  (RA_CC_….csv): kaart = rekening met dat nummer (onbekende kaart = melding met aantal, regels overgeslagen); ontdubbelen op
  Rekening + Transactiereferentie (uniek per kaart, niet over kaarten); NaamTegenpartij = eerste 25 tekens van de
  omschrijving (vaste breedte: winkel 25, plaats 13, land 3), NaamInitierendePartij = kaarthouder, Tegenrekening leeg,
  Saldo na trn NULL (geen saldo in de export), oorspronkelijk bedrag/munt mee; AfgerekendVia eenmalig uit de export.
  Getoetst (alleen lezen) op de export van 11-11-2026: 671 regels, kaarten 6481/8960/2723, alles leesbaar. Niet in de
  database geïmporteerd. "Verrekening vorig overzicht" en "Koersopslag" zijn gewone regels.
- **Importdatum** (melding gebruiker bij de eerste creditcard-import): `banktransacties.Importdatum` is VARCHAR(25) met
  Access-tekst "9-11-2026 09:14:05"; een DateTime-parameter werd 26 tekens ("Data too long"). Nu `Importdatum()` als tekst
  in alle drie de inserts (CSV, creditcard, API). Gold dus ook voor de gewone CSV- en API-import; de regels tot 9-11-2026
  kwamen nog uit Access.

## Wat is er nieuw / changelog (11-11-2026)

Wens gebruiker: een changelog per datum, ook voor collega's, met namen. `CHANGELOG.md` (repo-root, met terugwerkende kracht
gevuld uit Git: 13-9-2026 = eerste commit als één blok, daarna 13-10 t/m 11-11-2026 per dag) wordt meegekopieerd naast de
dll (`EverythingApp.csproj`). `Services/Changelog.cs` leest hem (opnieuw als hij gewijzigd is); `Components/Pages/
WatIsErNieuw.razor` (`/nieuw`, Beheer ▸ Verbeteren ▸ Wat is er nieuw) met filter op onderdeel en zoeken; dagen na je vorige
bezoek krijgen "nieuw". `Components/Layout/NieuwKnop.razor` in de bovenbalk: "🆕 Nieuw" alleen als er iets is van na je
vorige bezoek (of je de pagina nog nooit opende). Onthouden per browser in localStorage `mde-nieuw-gezien` (geen database).

## BV op inkooporders (10-11-2026)

Script **`BestellingBv_MariaDB.sql`**: `Orders.BvID` (bestaande: BV van het project van de werkorder, anders 5254).
- **De BV volgt altijd het project** (besluit gebruiker 10-11-2026: een MPR-project = MPR, een MDE-project = AUTO; niet met
  de hand te kiezen). Opgeslagen in Orders.BvID voor de lijst/het filter en de historie. Nieuwe bestelling:
  `ProjectBvAsync(werkorder)` (Projects.Werkmaatschappij), anders MDE Automation.
- **Formulier**: veld "BV (volgt het project)" alleen-lezen (`VeldRaster` toont bij een alleen-lezen keuzeveld nu de naam
  uit de lijst); andere werkorder = BV van dat project. Zonder kolom verborgen.
- **Verkooporders**: het project "Verkoop jjjj" wordt per klant **en per BV** aangemaakt (andere BV: "Verkoop jjjj AFK"),
  met Werkmaatschappij = de BV van de VO; een bestaand project zonder Werkmaatschappij telt als AUTO. Zo volgt de BV van
  de inkoop vanzelf.
- **Lijst**: filter "Alle BV's", chip met de afkorting als het niet AUTO is.
- **Mag bestellen** (script **`BvMagBestellen_MariaDB.sql`**, `Relations.MagBestellen`, Relaties > tab BV): een werkorder
  van een project van een BV zonder dat vinkje wordt geweigerd (`Bestellingen.BvMagNiet`), net als een nieuwe bestelling
  (`NieuweBestellingAsync` gooit) en bestellen vanuit een verkooporder. Bij het aanmaken van de kolom: AUTO en MPR.
  Het BV-filter in de lijst toont alleen BV's met het vinkje (`BestelBvsAsync`, lijst "BestelBV"; alleen als het er meer
  dan één zijn), en de werkorders (formulier en Nieuwe bestelling) laten werkorders van projecten van andere BV's weg
  (`WerkordersZonderBestelrechtAsync`). Lijst "BV" blijft alle eigen BV's bevatten voor de naam van oude bestellingen.
- **Nieuwe bestelling** (`NieuweBestellingVenster`, parameters `Bvs`/`WerkorderBv`): bovenaan een BV-keuze (alleen BV's
  met Mag bestellen; bij één BV geen keuze), standaard de BV van je laatst gebruikte werkorder, anders AUTO. De werkorders
  tonen alleen projecten van die BV (`WerkorderBvsAsync`: open werkorders → BV van het project). Zonder werkorder krijgt
  de bestelling de gekozen BV; met werkorder volgt hij het project. Lokaal bekeken (AUTO: MDE-werkorders, MPR: nog leeg).
  BestellingBv_MariaDB.sql was op 10-11-2026 al gedraaid (AUTO 17.322, HOLD 380, ROB 139 bestellingen).
- **Mail aan de leverancier** (`BestelMailAsync`, `BestelMail.Html`): adresregel en naam onder de ondertekening van de
  BV van de bestelling; is het niet de standaard-BV (`Bestellingen:EigenRelatieId`, 5254) dan een blok "Graag de factuur
  richten aan" met naam, adres, btw-nummer uit Relations. Getoetst met een los programma (MPR wel, AUTO niet).
- **Inkomende factuur**: PO koppelen vult een lege administratie met de BV van de PO, of waarschuwt als ze verschillen
  (`IFactuurRepository.PoBvAsync`, `FactuurVenster.BvVanPo`).
- Ontvangst boekt nog steeds op de werkorder (projectmateriaal). Inkopen voor de eigen voorraad is een volgende stap.
- Niet in de browser getest met de kolom (script nog niet gedraaid); zonder kolom laadt Bestellingen zoals voorheen.
- **Projecten** (wens gebruiker 10-11-2026): filter "Alle BV's" (alle eigen BV's, opgeheven achteraan; leeg
  Werkmaatschappij telt als AUTO) via `TelProjectenAsync`/`ZoekProjectenAsync(..., bv)`; ✕ wist het mee. Nieuw project:
  keuze BV (alleen BV's met "Mag bestellen", `BestelBvsAsync`; zonder die kolom alle niet opgeheven), standaard de BV van het filter, anders AUTO; `NieuwProjectAsync(..., bvId)` zet
  Werkmaatschappij meteen (ook gebruikt door het verkoopproject van een VO; de losse UPDATE is weg). Lokaal bekeken:
  AUTO 1502 van 1506 open projecten, MPR nog 0; niet aangemaakt.

## Calculaties: de kostprijs volgt de activiteit (18-11-2026)

Melding Freek: bij het wisselen van rol (activiteit) veranderde de kostprijs niet. Oorzaak in `calculatieboom.html`
(change-handler van `data-veld="act"`): het tarief werd alleen ingevuld als de kostprijs leeg of 0 was. Nu
(`BoomAdres` `v=4`): een activiteit kiezen zet `r.kost` op het tarief van die activiteit (als dat > 0 is en afwijkt),
en een rekensom op de kostprijs vervalt. Was de kostprijs bij een urenregel **zelf ingevuld** (niet het tarief van de
vorige activiteit, of een eigen tarief zonder activiteit), dan gaat hij ook mee, met een melding die de oude prijs
noemt. "Uren · zonder activiteit (eigen tarief)" laat de kostprijs staan; naar "Materiaal / overig" wist de kostprijs
alleen als het nog het uurtarief was. Lokaal nagespeeld (geheugen, rechten tijdelijk open en teruggezet): negen
wissels, waaronder eigen prijs 70, materiaal 115,98 naar een activiteit en eigen tarief 80.

## Calculaties: artikel zoeken bij een materiaalregel (18-11-2026)

Wens gebruiker: bij "Materiaal / overig" in de artikellijst zoeken om de prijs op te halen; slim zoeken (losse delen van
de tekst, gescheiden door streepjes/spaties, als extra zoektermen); dubbelklik = uitgebreid zoekvenster.
- **Server**: `Services/ArtikelPrijsZoeker.cs` (singleton met de connection string, alleen lezen) en
  `GET /calculaties/api/artikelen?q=…&max=…` (Program.cs, in de groep `calcApi`) -> `{ termen, treffers: [{ id, code,
  fabrikantcode, omschrijving, merk, kostprijs, bron, leverancier, termen, van }] }`.
  `Termen(tekst)`: splitsen op spatie, `- _ / \ , ; + ( ) [ ] : |`, delen van minstens 2 tekens, hooguit 6 (de langste);
  een komma tussen cijfers splitst niet ("3x1,5") en zo'n term vergelijkt met komma = punt (`REPLACE(kolom, ',', '.')`).
  Een artikel hoeft maar **een** term te raken (code, fabrikantcode, omschrijving, merk `Brands.Name`, of het MDE-nummer),
  of de tekst zonder leestekens (`Compact`, "nxpf0630" vindt NX-PF0630). Volgorde op punten in SQL: hele tekst = code
  1000, alle termen 500, code begint ermee 300, in de code 200, compact 150, in de omschrijving 100 (alleen als de code
  hem niet heeft, anders wint een kit die het artikel noemt), per term in de code 30 en per geraakte term 10; daarna de
  kortste code. Maakdelen doen mee. Ca. 0,2-0,6 s op 54.000 artikelen (vier termen 1,6 s).
- **Prijs** = `Artikelen.VastgesteldeKostprijs` (26.590 artikelen); is die 0, dan de duurste leverancier zoals de Access-
  query Artikel_MaxInkoopprijs (`bron` = "leverancier", 159 artikelen; in het venster met een *). Geen prijs = melding,
  de kostprijs van de regel blijft staan.
- **Boom** (`wwwroot/calculatieboom.html`, blok "artikel zoeken bij een materiaalregel"; `BoomAdres` staat op `v=2`):
  typen in de omschrijving van een regel met soort `mat` -> na 250 ms `.artlijst` onder (of boven) het veld, 8 treffers,
  termen gemarkeerd; ↑ ↓ + Enter of klik kiest (keydown in de capture-fase, vóór de gewone Enter = volgende regel; zonder
  gekozen treffer doet Enter wat hij altijd deed), Esc sluit. Dubbelklik op de omschrijving, de link onderin de lijst of
  ⋯ ▸ "Artikel zoeken in de artikellijst…" = `openArtVenster` (overlay `.artachter`, 100 treffers, kolommen MDE, code met
  fabrikantcode, omschrijving met "2 van 3 termen", merk, leverancier, kostprijs; toetsen blijven in het venster).
  `kiesArtikel`: `r.kost` = prijs (niet bij een uitsplitsing Σ: dan een melding), leeg aantal wordt 1, `r.oms` =
  "code · omschrijving" als het vinkje "Naam van de regel vervangen…" aan staat (localStorage `calc-art-naam`, standaard
  aan; een lege naam wordt altijd ingevuld), en `r.art = { id, code, prijs, op }` voor de tooltip op de kostprijs
  (`artTitel`: uit welk artikel, wanneer, en of de regel er nu van afwijkt). `art` zit in de kern (bevroren = vast).
- Niet gedaan: zoeken in de detailregels van een uitsplitsing, en prijzen later in één keer verversen (`r.art.id` is
  daarvoor wel bewaard).
- **Artikelen plakken (vraag Freek, ook 18-11-2026):** knop "Artikelen plakken…" naast "Plakken uit Excel…"
  (`openPlakArt`, zelfde overlay met klasse `.artvenster.plak`; `BoomAdres` nu `v=3`). Stap 1: plakvak. `leesArtRegel`:
  met tabs = kolommen (een cel van 1-5 cijfers is het aantal, de eerste tekstcel wordt gezocht, de rest is `extra`);
  zonder tabs de hele regel, een aantal alleen als het erbij staat ("2x …", "… 2 st", "… x2"); een kopregel
  (`isKopRegel`) en lege regels vallen weg; hooguit 300 regels. Stap 2: `POST /calculaties/api/artikelen/lijst`
  (`ArtikelPrijsZoeker.ZoekLijstAsync`, de boom stuurt 10 regels per keer, de server zoekt er 6 tegelijk, hooguit 25 per
  verzoek; levert de code niets op, dan op `extra`) -> per regel de beste 5 en `zeker`. **Zeker** = precies een artikel
  heeft de tekst als eigen code (hoofdletters/leestekens tellen niet), of geen enkel en precies een als fabrikantcode.
  Voorkeuze in de boom: zeker = die ("gevonden"); niet zeker maar de beste heeft alle termen = die met "kijk na"; anders
  "geen artikel" (keuzelijst met de 5 en "geen artikel: alleen de tekst"). Vinkje per regel, aantal aan te passen,
  kostprijs samen onderin. `plakArtToe`: materiaalregels in de groep waar je staat (onder de gekozen regel, anders
  onderaan de groep; niets gekozen = groep "Geplakt"), naam "code · omschrijving" of de geplakte tekst (zelfde vinkje
  als het zoekvenster), `r.art` gezet; zonder artikel of prijs blijft de kostprijs leeg en zegt de melding hoeveel.
- **Volgorde bijgesteld** na de plakproef: eigen code 1000, alleen fabrikantcode 950 (artikel 28019 MAS0504021R5 heeft
  de fabrikantcode van 30670 MAS0504030R5), en `NIET MEER GEBRUIKEN` in de code = -300 (NX-OD5256 had drie artikelen).
- Getest lokaal (geheugen, rechten tijdelijk open en teruggezet): 13 regels met kopregel, tabs, "2x", "5 st", een
  omschrijving en een onbekende code; toevoegen in de nieuwe groep Geplakt; opslaan. Niet getest: een lijst van
  honderden regels (duur), plakken onder een gekozen regel.
- Getest: de zoeker tegen de echte artikellijst (scratchpad-console `artzoek2`: NX102, NX-PF0630, NA5-7W001B-V1,
  G2RV-ST500 24VDC, "nxpf0630", "kabel 3x1,5"); lokaal met `Calculaties__Geheugen=true` en rechten tijdelijk open
  (teruggezet): lijst onder het veld, kiezen met de toetsen, dubbelklik, kiezen in het venster, opslaan. Niet getest:
  donker thema, een bevroren calculatie (velden staan dan uit), twee gebruikers.

## Uitgaande factuur: materiaal van de werkorder (23-11-2026)

Verzoek Edwin: "bij een storingsorder met uren en materiaal (226040-05) wil ik bij het opmaken van de factuur zowel de
uren als de materialen kunnen selecteren; moet wel een keuze zijn, materialen importeren". In
`Components/UrenImportVenster.razor` (knop heet nu ＋ Uren en materiaal) staat het vinkje "Ook het materiaal van deze
werkorders tonen" (elke keer uit). Aan + een project gekozen: `IUrenImportRepository.GetMateriaalAsync(selectie)` geeft
`MateriaalRegel`s uit twee bronnen, voor de aangevinkte werkorders of anders het hele project, **ongeacht de periode**:
(1) uit de voorraad uitgegeven = `ProjectMaterialsDelivered`, per werkorder en artikel opgeteld (retour telt af);
(2) ingekocht op de werkorder = `Orderitems` (`Workorder-ID` van de regel, anders `Orders.Workorder-id`), zonder
geannuleerde bestellingen (`Status` 7) en `ToBeDeleted`. Prijs = `Artikelen.Verkoopprijs project` (bij een inkoopregel
via `MDE_ID`); 0 = "zelf invullen". Per regel een vinkje (standaard aan), knoppen Alles/Niets. Toevoegen zet ze op de
factuur zoals ＋ Pakbon: per werkorder een kopregel "Materiaal 226040-05 …" en dan code + omschrijving, aantal, prijs.
Alleen materiaal toevoegen (zonder uren) kan ook. **Er wordt niet bijgehouden of materiaal al gefactureerd is** (bij
uren wel, via de reservering); het venster zegt dat. Getest: de twee zoekvragen alleen lezend op de echte database
(226040-05 geeft de frequentieregelaar 3G3MX2-AB004-E, 1 stuk, € 254,75; in hetzelfde project een inkoopregel met
PO-nummer). **Niet getest:** het venster zelf (Financiën is lokaal bewust dicht en niet omzeild).

## Waarschuwingen bij publiceren: libplctag (23-11-2026)

`service-herstarten.bat` gaf tien keer CS0618 uit `Services/OmronPlc.cs`: libplctag 1.6.0 noemt `Tag<BoolPlcMapper, bool>`
en `Tag<LrealPlcMapper, double>` verouderd (libplctag.NET issue 406). Het pakket stond op `1.*`, dus een restore pakte
vanzelf 1.6.0. Gedaan, zonder de werking te veranderen: `#pragma warning disable CS0618` bovenin dat ene bestand en de
versie vast op `1.6.0` in `EverythingApp.csproj` (geen stille sprong naar een versie die het weghaalt). **Niet gedaan:**
omzetten naar de kale `Tag` met `GetBit`/`GetFloat64`; dat verandert hoe BOOL en LREAL gelezen en geschreven worden en
is alleen te testen tegen de echte gebouw-PLC. `TagBool` en `TagLreal` bestaan in 1.6.0, maar of die ook verouderd zijn
is niet nagegaan.

## Wie heeft de app open (23-11-2026)

Wens gebruiker ("ik ben de verantwoordelijke voor de app; een knop op de bovenste balk met wie er actief is", daarna
"mag op directie voorwaarde" en "de offline werknemers hoef ik niet te zien"). `Services/Aanwezigheid.cs` (singleton,
alleen geheugen): elk open tabblad meldt zich vanuit `MainLayout` met een eigen sleutel (`MeldAanwezig`: bij het laden,
bij elke `LocationChanged`; `Dispose` meldt af) met naam, werknemer, werkplek ja/nee en het adres. De naam is die van
de gebruiker, op een werkplek de naam van de werkplek, anders "niet ingelogd". `Components/Layout/AanwezigKnop.razor`
staat in de bovenbalk vóór ＋ Nieuw, alleen bij `Ik.Mag("Directie")` (op een werkplek dus nooit): 👥 met het aantal
mensen, en een paneel met per persoon de open pagina's (naam uit het menu via `Menu.WerkendeItems`, anders het adres)
en hoe lang hij daar al staat; ververst bij elke wijziging en elke 30 s zolang het open staat. Alleen wie de app open
heeft staat erin. Een gesloten browser blijft nog een paar minuten staan tot de app de verbinding opruimt. Los van
`BelCentrale.Online()` (die weet alleen óf iemand de app open heeft). Getest lokaal met twee tabbladen (voorwaarde
tijdelijk open en teruggezet): aantal, twee pagina's met hun menunaam. Niet getest: echte gebruikers, een werkplek,
het verdwijnen na het sluiten van een tabblad.

## Netwerk: vaste IP-adressen (23-11-2026)

Wens gebruiker: de lijst met vaste IP-adressen per groep uit Access in de app; "om het netwerk te mogen zien wil ik
een nieuwe vlag aan medewerkers hangen"; wachtwoorden "alleen zichtbaar op directieniveau en misschien helemaal weg
i.v.m. 1Password".
- **Tabellen bestaan al** (uit Access, ongewijzigd): `IPgroep` (Omschrijving, FromRange, ToRange) en `NetworkTopologie`
  (IPadres, Omschrijving, IPgroepID, LoginUser, LoginPassword, DomainName, WebserverPoort, Opmerking). 9 groepen, 45
  adressen; 12 adressen vallen buiten het bereik van hun groep (publieke en 192.168-adressen).
- **Tools ▸ Claude Shares** (wens van Arnold, 24-11-2026; script **`ClaudeShares_MariaDB.sql`**, zelf draaien):
  `/tools/claude-shares`, `Components/Pages/ClaudeSharesPagina.razor` + `Services/ClaudeShares.cs` (singleton; met
  `ClaudeShares:Geheugen` in het geheugen). .md- en .txt-bestanden bij een project, per document versies (tabellen
  `ClaudeShares` en `ClaudeShareVersies`). Elke versie is een bestand in de **filestore, soort 345**
  (`ClaudeShares.StoreType`, MasterID = ShareID; keuze gebruiker, eerst stond de tekst in de database);
  `FilestoreService.MagSoortZien` laat die soort alleen aan Engineering zien. Schrijven vraagt een gekoppelde
  werknemer (FK ToegevoegdDoor). Keuzes
  gebruiker: eigen pagina, naam "Claude Shares", nieuw recht **Engineering** (`Werknemers.Engineering`,
  `HuidigeGebruiker.MagEngineering` = recht of Directie, zonder gekoppelde werknemer ook), vervallen zetten/hernoemen
  alleen plaatser en Directie, alleen md/txt, terugzetten = de oude tekst als nieuwe versie. Er wordt nooit iets
  verwijderd. Slepen zonder eigen script: een onzichtbare `InputFile` over het vlak (`.cs-invoer`), met een nieuwe
  `@key` na elke upload. Tonen met `ActMarkdown.Html(tekst, document: true)` (gewone regelovergangen, geen
  #kaartlinks, HTML en onveilige links eruit). Downloaden: `GET /claude-shares/versie/{id}`. Link naar een document:
  `?project=&doc=`. Nog niet: zichtbaar op het Activity board of bij Projecten (gebruiker: later), zoeken in de tekst.
- **Planning, stap 1** (wens gebruiker 25-11-2026; script **`Planbord_MariaDB.sql`**, zelf draaien): eigen menu
  **Planning** (`/planbord`, `Components/Pages/PlanbordPagina.razor`, `Services/Planbord.cs`, singleton;
  `Planbord:Geheugen` = in het geheugen, met `Planbord:Proefbestand` = pad van een export om lokaal mee te testen).
  **Vervangt Tom's Planner** (besluit gebruiker: "we willen ervan af"; eenmalig overzetten, verlof meenemen) en de
  oude platte Projectplanning (`/planning`, `Planning.razor`, tabel `Planning`: nooit gevuld, uit het menu, gemarkeerd
  NIET MEER IN GEBRUIK). Opzet zoals Tom's Planner: `PlanbordRijen` = een boom van groepen en activiteiten (`OuderID`,
  `Volgorde`, `Naam`, `Resource` als vrije tekst, `Nummer` = het rijnummer uit de export; `RelatieID`/`ProjectID`/
  `WerkorderID` staan er al voor het **later koppelen van een groep aan klant, project of werkorder**, zoals het
  Activity board), `PlanbordItems` = per rij de balken (Start–Einde) en symbolen (`Symbool` = 1, alleen Start) met
  `Legenda` (Done, To Do, Periode, Out of office, Vertraging, Milestone, Delivery, Customer dependency, M-Pede …) en
  `Kleur` (hex uit de export, of het symboolnummer). **Export lezen** (`Planbord.LeesExport`, eigen CSV-lezer): een
  rij met meer balken staat er meer keren in; de ouder volgt uit het rijnummer ("24.3.1" hangt onder "24.3"); datums
  `M/d/yyyy h:mm:ss tt`. `ZetOverAsync` **vervangt alles** (transactie, blokken van 200, eigen RijID's); alleen
  Directie, met voorvertoning en bevestiging. De export van 25-11-2026: 68 groepen, 1.730 rijen (tot 7 lagen), 1.680
  balken, 98 symbolen, april 2024 – november 2030. **Scherm**: boom links (naam, wie), tijdbalk rechts; de plek van een
  balk is een percentage van het tijdvak (`Pos`: 8:00 = begin van de dag, 12:30 = halverwege, 17:00 = eind), dus
  geen horizontaal schuiven maar bladeren (‹ Vandaag ›) en 13/26/52/104 weken. Een dichtgeklapte groep toont gearceerd
  waar eronder iets gepland staat (`Samenvatting`). Standaard zonder groepen waar na vier weken geleden niets meer in
  staat ("ook wat voorbij is"). Zoeken op activiteit of persoon klapt de treffers uit. Stijlen `plb-…` (`pb-` was al
  van een ander onderdeel).
  **Stap 2, bewerken (25-11-2026)**: voor het nieuwe recht **Planner** (`Werknemers.Planner`, script opnieuw draaien;
  `HuidigeGebruiker.MagPlannen` = recht of Directie; kijken mag iedereen). **Balken**: verslepen en aan de rand
  langer/korter trekken met het bestaande script `mdePlan` in App.razor (pointer events, klikt per dag vast; uitgebreid
  met `.plb-balkje`/`.plb-symbool` in `.plb-tijd` in `.plb-bord[data-dagen]`, laten vallen op `.plb-rij[data-groep]`;
  het script zet na het slepen de oude inline breedte terug, `_mdeBreedte`), dat `Versleep(id, dagen, rij)` en
  `VeranderRand(id, links, dagen)` aanroept (`[JSInvokable]`). Een klik op een balk opent het venster (soort uit
  `Planbord.Balksoorten`/`Symboolsoorten`, van/tot met dagdeel: 8:00, 12:30, 17:00, tekst, opmerking, verwijderen);
  dubbelklik op de tijdbalk = nieuwe balk vanaf die dag (`mdeBreedte` geeft de breedte, `OffsetX` de plek).
  **Rijen**: rechtermuismenu (balk, symbool, rij eronder, rij erna, naam en wie, verwijderen met alles eronder na een
  vraag), knop **+ Groep**, en een rij verslepen in de boom zoals in de wiki (op een rij = eronder, op de strook
  `.plb-tussen` = ervoor; `VerplaatsRijAsync` nummert de buren opnieuw). `Planbord.Gewijzigd` laat elk open scherm
  opnieuw lezen (`_eigen` voorkomt dubbel lezen op het eigen scherm). Verwijderen is hier echt weg (zoals in Tom's
  Planner), er is geen ongedaan maken. **Niet getest:** tegen de echte tabellen, twee mensen tegelijk, donker.
  **Stap 3, koppelen (25-11-2026, "bouw stap 3")**: een rij (bedoeld voor groepen, mag op elke rij) koppelen aan een
  project, werkorder of klant: `Planbord.KoppelAsync(id, projectId, relatieId, werkorderId, …)` zet er één en maakt de
  andere twee leeg (alle drie leeg = ontkoppelen); de kolommen bestonden al, dus **geen nieuw script**. `AllesAsync`
  leest de namen mee (LEFT JOIN `Projects`, `Workorders` + het project ervan, `Relations`) in `PlanRij.KoppelKort`
  (nummer of klantnaam, het lapje `.plb-koppel` achter de naam), `KoppelTekst` (wolkje) en `KoppelProjectId` (link
  `projecten?project=`, ook voor een werkorder). Scherm: rechtermuismenu ▸ Koppelen…, venster met Project / Werkorder /
  Klant en een zoekvak met dezelfde zoekfuncties als het Activity board (`HaalTreffers`: nieuwste projecten, open
  werkorders, klant vanaf twee tekens), en Ontkoppelen. In de geheugenmodus geeft het scherm nummer en naam mee (de
  namen zijn daar niet op te zoeken; een werkorder heeft er dan geen link). **Getest:** lokaal in het geheugen
  (project, werkorder, klant, wijzigen, ontkoppelen) en de leesquery alleen-lezen tegen de echte tabellen. **Niet
  getest:** het wegschrijven naar de echte tabel, donker.
  **Stap 4, wie = werknemers (25-11-2026, "bouw stap 4"; `Planbord_MariaDB.sql` opnieuw draaien voor de tabel
  `PlanbordRijWerknemers`)**: een rij heeft nul of meer werknemers (`PlanRij.Werknemers`) en daarnaast de vrije tekst
  `Resource` voor wie geen werknemer is. Zonder de tabel (`WieAanwezigAsync`) blijft alles vrije tekst zoals voorheen.
  `PersonenAsync` = werknemers met `Persoon`, vijf minuten onthouden, met `Kort` (`MetKorteNaam`: voornaam; "Jan B."
  als er meer in dienst zo heten; uit dienst voluit). Kolom Wie = korte namen + de tekst (`WieTekst`, wolkje voluit;
  het zoekvak zoekt in beide). Rijvenster: lapjes met ×, keuzelijst "+ werknemer…", en het tekstvak "Wie anders".
  **Namen koppelen…** (knop naast + Groep zolang er nog namen als tekst staan): alle losse namen uit de tekst
  (`Planbord.Namen` splitst op , / ; & +) met aantal en een keuzelijst, vooraf ingevuld door `Planbord.Voorstel`
  (precies één werknemer in dienst op korte naam, hele naam, voornaam of achternaam); `KoppelNamenAsync` maakt van de
  gekozen namen op elke rij een koppeling en haalt ze uit de tekst (één transactie, na een vraag; niet terug te
  draaien). Let op: een achternaam als roepnaam ("Franke") wordt in de kolom de voornaam. **Getest:** lokaal in het
  geheugen met de echte export en de echte werknemerslijst (883 rijen gekoppeld, meerdere werknemers op een rij,
  weghalen). **Niet getest:** tegen de echte tabel, donker.
  **Kleur van een rij (25-11-2026; kolom `PlanbordRijen.Kleur`, zelfde script opnieuw draaien)**: tien vaste kleuren
  (`Planbord.Rijkleuren`), te kiezen in het rechtermuismenu (een rij bolletjes, meteen in beeld; bewaart meteen via
  `KleurAsync`) en in het rijvenster (menukeuze heet nu "Wijzigen…"). Zonder de kolom (`KleurAanwezigAsync`) is er
  geen kleurkeuze. Beeld: `.plb-gekleurd` met `--plb-rijkleur` = een streep links en een tint van 22% achter Activiteit
  en Wie (niet op de tijdbalk). Geschiedenis: tint ("beetje roze") → volle kleur met `--plb-rijtekst` (`Leesbaar`)
  → "te fel", terug naar de tint; `--plb-rijtekst` wordt nog gezet maar niet gebruikt.
  **Knoppen weg (25-11-2026, verzoek)**: "Namen koppelen…" staat niet meer op het scherm (venster en
  `KoppelNamenAsync` bestaan nog, niet in gebruik) en "Tom's Planner overzetten…" alleen nog bij een lege planning.
  **Schuiven (25-11-2026)**: `.plb-pagina` is een kolom van 100% hoog en alleen `.plb-bord` schuift (de kop plakt
  daarin bovenaan); knoppen en legenda blijven staan. Daaronder `.plb-schuif`: een `range` in weken die `_van` zet
  (`SchuifStand`/`SchuifMax`, bereik `_bereikVan`–`_bereikTot` = eerste tot laatste balk, bepaald in `Laad`); de
  tijdbalk zelf is niet breder dan het scherm, er wordt dus per week opnieuw getekend.
  **Overzicht per persoon (25-11-2026)**: keuzelijst `.plb-wiefilter` naast het zoekvak; `_wieFilter` = "w:ID"
  (gekoppelde werknemer; telt ook als zijn korte naam of voornaam nog als tekst staat) of "t:naam" (naam uit de
  tekst). Werkt via hetzelfde mechanisme als zoeken (`Treft` = zoektekst en persoon, `Filtert` klapt alles open), maar
  volgt wel het vinkje "ook wat voorbij is". **Van project naar planning**: `Planbord.VoorProjectAsync` (project zelf
  of een werkorder ervan) vult in Projecten het zijblok Planning met links `planning?rij=ID`; de pagina (`RijQuery`,
  `ToonRij`) klapt de groepen erboven open, zet filters uit, markeert de rij en schuift hem in beeld (`mdeInBeeld`).
  Zelfde blok bij een werkorder (`VoorWerkorderAsync`, in Projecten) en bij een klant (`VoorKlantAsync`, in
  Relaties: de klant zelf, zijn projecten en de werkorders daarvan; hooguit 20). `ToonRij` schuift ook de tijdbalk:
  staat er van de rij en wat eronder hangt niets in beeld, dan naar de eerste balk die nog loopt of komt (anders de
  laatste), twee weken ervoor.
  **Tab Planning in Projecten (probeersel 25-11-2026)**: `Components/ProjectPlanning.razor`, alleen als
  `_planRijen` niet leeg is. `Planbord.VoorProjectOverzichtAsync` (leest alles met `AllesAsync` en filtert op de
  gekoppelde rijen en wat eronder hangt) geeft `PlanRegel`s: mijlpalen = alle symbolen, taken = balken. De tab toont
  de mijlpalen vanaf vandaag (knop "Ook wat voorbij is") en de balken waar vandaag in valt (zonder "Out of office"),
  met de resterende tijd in kalenderdagen/weken/maanden; binnen een week oranje. Alleen lezen.
  **Wie oranje (25-11-2026)**: de kolom Wie wordt per naam getekend (`WieDelen`); een naam uit de tekst die bij geen
  werknemer in dienst past (korte naam, hele naam, voor- of achternaam; `_geenWerknemer`, bepaald in `Laad`) krijgt
  `.plb-geen-wn`. Een naam die bij meer collega's past ("Verschuure") is dus niet oranje.
  **Dagen in de kop (26-11-2026)**: `.plb-dagen` onder de weeknummers (tot 26 weken); zichtbaar via een container
  query op de breedte van het bord (`.plb-bord.w4` vanaf 810 px, `.w8` 1170, `.w13` 1500, `.w26` 2550: ± 11-13 px per dag);
  op hetzelfde moment krijgen de rijen een raster per dag (`--plb-raster`, weeklijn iets donkerder).
  Keuzes 4 en 8 weken erbij. `.plb-pagina` heeft geen maximale breedte meer (breed scherm).
  **Slepen in de kop (26-11-2026)**: `.plb-kop .plb-tijd` vastpakken en naar links/rechts slepen roept per hele week
  `SchuifWeken` aan (tweede blokje bij `mdePlan` in App.razor). `Vandaag` zet bij 4 of 8 weken minder weken terug
  (anders viel vandaag buiten beeld) en `KiesWeken` houdt vandaag in beeld. Knop "✕ Filter" = `FilterUit`.
  Rasterlijnen: `--plb-weeklijn` (1,5 px) en `--plb-daglijn`.
  **Filters onthouden (26-11-2026)**: `mdeOpslag` met sleutel `mde-plan-filters-<werknemer>` (dus per account per
  browser): groep, weken, ook-voorbij en persoon als één tekst (`Voorkeur`). `LeesVoorkeur` een keer na het laden
  (alleen wat nog bestaat), daarna bewaart `OnAfterRenderAsync` elke wijziging; niet bij `?rij=`.
  **Filter in het menu (26-11-2026)**: rechtermuismenu ▸ "Filter op groep: …" (`FilterGroep`: `_groepFilter` = de
  bovenste groep van de rij (`Top`), alles eronder open), "Filter op wie: …" per naam op de rij (`FilterWie` via
  `WieCode`), en "Filter wissen" (`FilterUit`) als er een filter aan staat.
  **Bediening (25-11-2026)**: dubbelklik op `.plb-naam` = `BeginRij` (wijzigen); open/dicht alleen met `.plb-pijl`
  (de naam klapt niet meer); rechtermuismenu van een rij met rijen eronder: Alles uitvouwen / Alles inklappen (`Vouw`).
  **Groepfilter (25-11-2026)**: keuzelijst met de groepen van het bovenste niveau (`_groepFilter`, `KiesGroep`);
  `Zichtbaar` slaat de andere over en negeert dan "voorbij"; te combineren met zoeken en het filter per persoon.
  **Ongedaan maken (25-11-2026)**: het scherm houdt een stapel `_terug` bij (hooguit 30; `Onthoud(wat, terug)` na elke
  geslaagde `Doe`), `OngedaanMaken` (`[JSInvokable]`, via het bestaande `mdeUndo` = Ctrl+Z, en de knop ↶) draait de
  laatste terug. Een verwijderde rij of balk komt terug met zijn oude nummers (`Planbord.HerstelRijenAsync`,
  `ZetItemTerugAsync`: INSERT met het ID erbij), zodat oudere stappen op de stapel blijven kloppen. Alleen eigen
  wijzigingen van dat open scherm, geen "opnieuw"; heeft een collega intussen hetzelfde gewijzigd, dan wint de stap
  terug. **Niet getest:** terugzetten tegen de echte tabellen.
  **Nog niet** (volgende stappen): iets doen met de koppeling (bv. uren of status uit het project tonen)
  (bv. vanuit het project naar de planning); niet in de export: welke
  groepen open stonden en de kleur van de groepsbalk. **Niet getest:** overzetten naar de echte tabellen.
- **Artikelen ▸ Inventor-boom** (wens gebruiker 25-11-2026; geen script): tegel in de module Artikelen
  (`/artikelen/inventor-boom`, `Components/Pages/InventorBoomPagina.razor`; eerst een knop naast "+ Artikel") toont
  `Components/InventorBoomVenster.razor` ingebed (`Ingebed`; het kan ook nog als venster), een leesscherm op **`InventorAssemblyTree`** (`Services/InventorBoom.cs`,
  singleton, alleen lezen). Die tabel vult de knop Stuklijst van de Inventor-add-in. **Sinds 26-11-2026 twee
  tabellen**: de hoofdtabel `InventorAssemblyExport` (een regel per export: ArtikelID, Samenstelling = bestandsnaam,
  Commentaar, AantalRegels, CreatedBy/At, Computer, Uitgave) en in `InventorAssemblyTree` de kolom
  `InventorAssemblyExportID`; de pagina kiest op de hoofdtabel (`ExportsAsync`, nieuwste eerst) en leest de boom met
  `RegelsAsync(exportId)`; zonder hoofdtabel een melding (`HoofdtabelAanwezigAsync`). In de boom:
  `Volgnummer`/`ParentVolgnummer`/`Level`, een MDE-artikel
  alleen met `ArtikelID` (tekst leeg, dan de naam uit `Artikelen`). Rood = geen ArtikelID. De door de gebruiker
  genoemde `InventorProjectBOM`/`InventorProjectBOM_Items` zijn niet gebruikt: Items is leeg (koppen uit feb–mrt 2025).
  **Alias koppelen (26-11-2026)**: een regel zonder ArtikelID met een Partnumber krijgt "🔍 Zoek artikel"
  (`ArtikelZoekVenster`); na de keuze zet `InventorBoom.AliasToevoegenAsync` de naam in **`MDEalias`** (`MDE_ID` =
  ArtikelID, `Alias`, `ToegevoegdDoor/Op`, `BronToevoeging` 'INV', zoals de oude Access-koppeling). De export zelf
  wordt niet gewijzigd: `RegelsAsync` zoekt bij het lezen de alias erbij (`ViaAlias`, lapje "alias"). Een alias die al
  bij een ander artikel staat wordt geweigerd. Recht: Artikelbeheer of Directie. **Niet getest:** het schrijven
  (lokaal geen login, en het zou in de echte aliaslijst schrijven).
  **Later:** hieruit artikelsamenstellingen maken, aangevuld met wat niet in Inventor getekend is (kabels).
  **Negeren, "dummy" (wens gebruiker 1-12-2026; script `InventorNegeer_MariaDB.sql`, zelf draaien):** een rode regel
  kan genegeerd worden: knop **Negeren (dummy)…** in het koppelscherm (`ArtikelZoekVenster.OpNegeer`), dan een
  dialoogje met **alleen onder deze samenstelling** of **overal** en een optionele reden. De regel is dan grijs
  (`ib-dummy`), heeft een ovaal "dummy" (klik of dubbelklik = herstellen, na een vraag) en doet niet mee in
  Artikeldatabase bijwerken (`InvImpInvoer.Genegeerd`; `InvImpPlan.Genegeerd` telt ze). Tabel **`InventorNegeer`**
  (`OuderReferentie`, `Referentie`, `Partnummer`, `Reden`, `Door`, `Op`): de sleutel is het **bestand uit Inventor**
  (`InventorAssemblyTree.InventorReference` = GUID + bestandsnaam, sinds 30-11-2026), niet de regel van een export, zodat
  het voor elke volgende export geldt. Bewust niet de GUID alleen: een kopie van een part houdt de GUID van het
  origineel. `OuderReferentie` leeg = overal; `Referentie` leeg = op naam, voor een regel zonder bestand (virtuele
  component, of een export van voor 30-11-2026). De hoofdsamenstelling van de export staat er bewust niet in (voorstel
  van de gebruiker was assembly + ouder + part): een dummy onder samenstelling P is dat in elke machine waar P in zit.
  Het rekenwerk staat in `Services/InventorNegeren.cs` (`Past`, `Bepaal`; zonder database): `RegelsAsync` zet per
  regel `Negeer` (zelf genegeerd) of `DummyVia` (hangt onder een genegeerde samenstelling: **die neemt alles eronder
  mee**), `Dummy` = een van beide; de regel voor deze samenstelling gaat voor op "overal"; de samenstelling van de
  export zelf wordt nooit genegeerd. Zonder de tabel of de kolom werkt de boom gewoon (`NegeerTabelAanwezigAsync`).
  Negeren wint van een artikel of alias die de regel later krijgt (hij blijft dummy tot hij hersteld is); het scherm
  biedt negeren alleen aan bij een regel zonder artikel. Recht: Artikelbeheer of Directie.
  **Getoetst:** het rekenwerk en het importplan met een los proefprogramma tegen de gebouwde dll (19 controles), de
  leesquery's tegen de echte tabel (het script is op 1-12-2026 door Peter gedraaid; de tabel is nog leeg).
  **Niet getest:** het scherm in de browser, en negeren en herstellen (het schrijven) tegen de database.
- **Tools ▸ Licenties** (wens gebruiker 25-11-2026; script **`Licenties_MariaDB.sql`**, zelf draaien):
  `/tools/licenties`, `Components/Pages/LicentiesPagina.razor`, `Services/Licenties.cs` (`MPedeLicenties`, singleton;
  `Licenties:Geheugen` = alles in het geheugen met een testsleutel). Een **tegel per product** (`?product=`): nu
  **M-Pede Robotics** (`mpede`); **Padplanning** staat er uitgeschakeld bij (volgt later, mogelijk met eigen velden en
  dus een eigen tabel). De licentiecode komt uit het Python-programma van Gerard (`MPR_DebugTool.pyw` op de
  projectschijf; de rest daarvan blijft een los programma): FNV-1a 32 bit over het serienummer van de J3-drive (4 bytes,
  laagste eerst) + een geheime sleutel van 24 bytes = `Robot.Config.LicenseKey` (`MPedeLicenties.Bereken`; in de PLC
  `nMPR\nService\mprLicenseCode`). **De sleutel** staat in appsettings.json (`Licenties:MPedeSleutel`, 48 hex-tekens uit
  `mpr_license.key`) en komt nooit in beeld, logboek of Git; zonder sleutel is de lijst te lezen maar maakt de app
  geen code. Uitgegeven codes: tabel `LicentiesMPede` (datum, serienummer, code, robot, notitie, door, vervallen) in
  plaats van `licenses_issued.csv`; dat bestand neem je op het scherm over (`ImporteerAsync`: rekent elke code opnieuw
  uit en weigert de regel als hij afwijkt, wat meteen de sleutel controleert). Regels uit Gerards programma
  overgenomen: serienummer decimaal/`16#`/`0x`; robotnummer verplicht; een serienummer dat er al staat geeft eerst de
  vraag "toch toevoegen"; precies dezelfde regel (serienummer, robot, notitie) nooit tweemaal.
  **Scherm (tweede ronde, wens gebruiker 25-11-2026):** rechts de lijst, een klik op een regel toont links de gegevens
  met de code (zoals het Python-programma); daaronder **+ Nieuwe licentie**, die een venster opent. Daarin kies je het
  **product** (`RobotTypesAsync`: producttypes met een drivepositie 4, nu MPR-1) en het **serienummer van de robot**
  (typen met voorstellen, of de **QR-code op de robot fotograferen**: `FotoVak AlleenTelefoon` of een foto kiezen, en
  `Services/QrLezer.cs` leest de tekst met ZXing + System.Drawing; `Kern`/`ZoekRobot` maken van "MPR-1-0056" robot 56).
  Het **serienummer voor de licentie = de vierde drive in de EtherCAT-keten** = attribuut met bron
  `drive:2:serienummer` op de RZ-print (MPR-PCBA-RZ) onder de robot (`MPedeLicenties.DriveBron`,
  `DriveVanRobotAsync`); nagekeken op de overgenomen licenties, hun serienummers staan precies daar. Niet uitgelezen of
  twee verschillende waarden = melding en met de hand invullen (het veld blijft te wijzigen; "Ander (met de hand)" kan
  ook). De regel bewaart `ProductID` (kolom erbij: script opnieuw draaien; zonder de kolom werkt alles, zonder
  koppeling) en de robot als tekst "MPR-1 · 57". **Wissen** (was Vervallen) vraagt om bevestiging en zet `Vervallen`
  op 1: de regel blijft in de tabel en is terug te halen via "ook gewiste", zodat na te gaan blijft welke codes zijn
  uitgegeven (keuze van mij). Getest lokaal met nepgegevens en een gemaakte QR-afbeelding; **niet getest**: een echte
  foto van een telefoon, de zoekvragen tegen de echte Producten-tabellen in de app, en wat er precies in de QR-code
  op een robot staat (het label van de Altec-printer zet het serienummer erin).
  Recht: nieuwe kolom `Werknemers.Licenties` (`HuidigeGebruiker.MagLicenties` = recht of Directie, **zonder** de
  uitzondering "niet gekoppeld"); `WerknemerVelden`, `Menu`, `MainLayout`, `Module.razor` kennen het. Getoetst tegen
  de Python-berekening met een testsleutel (zelfde codes); **niet getest** met de echte sleutel, de echte tabel en
  het recht.
- **Tools ▸ Licenties ▸ Padplanning** (2-12-2026, opzet van Arnold `LICENSE-WEB-SPEC.md`, buiten de repo; script
  **`LicentiesPadplanning_MariaDB.sql`**, door Peter gedraaid op 2-12-2026): de License Manager van MPR
  PathPlanning in de app, `?product=padplanning`. `Services/PadplanningLicenties.cs` (singleton; alle regels, geen
  WPF/Blazor) en `Components/PadplanningLicentieBeheer.razor` (tabs Klanten, Aanvraag innemen, Alle machines,
  Logboek, Sleutels; parameter `Beheer` = Directie). Tabellen `PpLic*` (klant › project › machine › pc, aanvragen,
  licenties met het bestand als BLOB, sleutels alleen publiek, logboek); id's zijn de GUID's van het
  bureaubladprogramma. **Besluiten gebruiker:** in de MDE-app (geen eigen schil), wachtwoord bij elke
  ondertekening, recht Licenties of Directie (sleutels maken/intrekken alleen Directie), alles in een keer.
  - **Contract** (afgeleid uit de 14 bestaande licenties en nagerekend, want `LICENSE-TOOL-SPEC.md` en de broncode
    van het bureaubladprogramma zijn niet gevonden): ondertekend wordt de payload-JSON op een regel zonder
    witruimte, velden in vaste volgorde (Format, LicenseId, Type, MachineId, Integrator, MachineName, Location,
    IssuedAt, ValidUntil, AllowVirtualMachine, KeyId); ECDSA P-256 + SHA-256, handtekening r‖s (64 bytes) Base64;
    `PathPlanning.lic` = `{ "Payload": …, "Signature": … }` met 2 spaties, CRLF, geen BOM. `MaakPayload`,
    `MaakBestand`, `Controleer`, `ControleerAlles` (knop "Alle licenties narekenen").
  - **Sleutel in appsettings.json (besluit Peter na overleg met Arnold, later op 2-12)**:
    `Licenties:PadplanningSleutels:<KeyId>` = de privésleutel **onversleuteld** (Base64 op een regel, PKCS#8 of EC,
    of PEM); dan ondertekent de app zonder wachtwoord (`SleutelInInstellingen`, `LeesSleutel`) en is het recht
    Licenties de enige drempel. Staat een KeyId er niet, dan geldt de route hieronder (bestand + wachtwoord).
    Lokaal getest met een eigen testsleutel; door Peter met de echte sleutel in gebruik genomen (2-12-2026).
  - **Sleutel als bestand**: het versleutelde bestand `<Licenties:PadplanningMap>\keys\<KeyId>.key` op de server; het
    wachtwoord typt de gebruiker en gaat alleen mee met de aanroep (`GeefUitAsync`), staat nergens. Na het
    ondertekenen controleert de dienst met de publieke sleutel voor er iets bewaard wordt. Een oude actieve licentie
    van hetzelfde soort op die pc wordt Superseded (met een vinkje vooraf). Status gaat alleen vooruit.
  - **Overzetten** (een keer, alleen in een lege administratie): `LeesBron` leest `database.json` (Version 2),
    `eventlog.txt` en `Licenses\…` uit dezelfde map en rekent elke licentie na; klopt er iets niet, dan niets.
    De `.key`-bestanden worden daarbij niet geopend.
  - **Eigen interpretatie, nakijken met Arnold**: teksten in een licentie alleen ASCII 0x20–0x7E zonder `"` en
    `\` (anders geweigerd, omdat de escaperegels van het origineel onbekend zijn); de controle van een aanvraag
    (Format 1, geldige Machine ID, hooguit 64 kB); de waarschuwingen (virtuele pc, zelfde MachineGuid of SMBIOS bij
    een andere pc, oude rekenwijze); proef hoogstens 365 dagen. Geen testvectoren (§13), geen e-mail, geen slepen.
  - **Getest lokaal in geheugenmodus** (`Licenties:Geheugen`, kopie van de gegevens zonder `keys`): overzetten
    (2/4/8/12/17/14/2/86, alle 14 nagerekend), machinekaart, testsleutel maken, aanvraag innemen met
    waarschuwingen, fout wachtwoord, volledige licentie ondertekenen en narekenen, Alle machines, Logboek.
  - **In gebruik sinds 2-12-2026**: Peter heeft het script gedraaid, overgezet (13:01; in de database nagekeken:
    2/4/8/12/17/14/2 en 87 logregels, bij alle 14 licenties klopt de SHA-256 van de payload en staat de
    handtekening in het bestand), de echte sleutel in appsettings.json gezet en een licentie uitgegeven die in de
    applicatie werkt ("getest en het werkt"). Het bureaubladprogramma hoort daarmee niet meer gebruikt te worden.
    **Door mij niet getest:** proeflicentie vervangen, status wijzigen, de wijzigvensters, CSV, donker thema, en
    het recht voor iemand zonder Directie.
- **Testrecept: controle tot Stop, en een meter** (wens Peter, 2-12-2026; recept "Nulpositie instellen" van de
  Swivel). Stap `wacht` met `"tot_stop": true` (agent **1.28.0**, `_stap_wacht` in `MdeAgent/mde_agent/taken/mde.py`):
  de monitor meet door tot Stop (hooguit `seconden`, standaard 3600); die Stop wordt opgebruikt (`_STOP.clear()`),
  de stap is geslaagd en het recept loopt door. De agent breekt de werker 8 s na Stop af, dus wat erna komt moet kort
  zijn. Een oudere agent wacht gewoon en meldt na Stop MISLUKT. `ExemplaarWerk.StartRecept` volgt zo'n recept tot
  4 uur. Een monitor-object met `min` en `max` krijgt in Test PCB een **meter** (`prod-mde-meter`: baan, wijzer,
  streepje op nul). Script **`DriveRecepten_SwivelNulpositie2_MariaDB.sql`** (gedraaid 2-12-2026, nagekeken; werkt het bestaande
  recept bij). **Aanname**: posities in 0x6010:1 en :2, INT, -512..512. Getoetst: de stap zonder hardware
  (scratchpad `totstop_toets.py`); **niet getest**: de meter in het venster, het recept op een echte Swivel, en of
  de werker na Stop binnen 8 s klaar is.
- **Testrecept: controle afronden met Klopt** (punt Tim 10-12-2026: "Stop = klaar" gaf MISLUKT; de agent op die
  werkplek was vermoedelijk ouder dan 1.28.0, niet nagekeken). Loopt een stap `wacht` met `tot_stop`
  (`DriveRecept.ControleStap(nr)`), dan toont het testvenster een balk met **✓ Klopt, afronden**
  (`BevestigControle`: zet `_controleOk` en stuurt Stop). In `StartRecept` bepaalt de keuze van de gebruiker de
  uitslag als het recept op Stop in die laatste stap eindigde en de rest goed was: Klopt = GESLAAGD + venster
  "goed doorlopen" (`_klaarMelding`), rode Stop = MISLUKT "gestopt zonder de controle te bevestigen". Dat gaat voor op
  wat de agent meldt (voor 1.28.0: mislukt; 1.28.0: geslaagd), dus het werkt met beide. De controle moet de laatste
  uitgevoerde stap zijn; staat er nog iets achter, dan geldt de uitslag van de agent. " (Stop = klaar)" wordt uit
  stapnamen weggelaten bij het tonen; script `DriveRecepten_ControleKlopt_MariaDB.sql` haalt het uit de recepten.
  **Niet getest**: met een echte agent en slave (lokaal is er geen agent); alleen gebouwd.
- **Testrecept: stap `melding`** (wens Peter 10-12-2026; agent **1.29.0**, `_stap_melding` in
  `MdeAgent/mde_agent/taken/mde.py`): `{"stap":"melding","tekst":"…","geluid":true,"seconden":3600}`. De agent wacht
  op `{"klaar":true}` via de invoer (zoals bediening); de app toont het venster (`ExemplaarWerk.HuidigeMelding`, ook als
  het testvenster dicht is) met OK en Stop, en speelt bij `geluid` één keer per stap `mdeSignaal` (App.razor) vanuit
  `OnAfterRenderAsync`. Alleen op het hoogste niveau (`DriveRecept.Melding(nr)`; in een herhaal-blok weigert de
  controle). Niet bevestigd binnen de tijd = mislukt. Een oudere agent meldt "onbekende bouwsteen". Recept
  **Spoeltest** (`DriveRecepten_Spoeltest_MariaDB.sql`, bij elk type met "Vacuüm en blaas") gebruikt het.
  **Niet getest**: alles hiervan met een echte agent; de agent 1.29.0 is niet gebouwd of uitgegeven.
- **Activity board: persoonlijke boards** (wens Peter 10-12-2026). Kolom `ActivityBoards.PersoonlijkVan`
  (script `ActivityBoard_Persoonlijk_MariaDB.sql`; zonder het script is er niets te zien). Besluiten: ook Directie
  ziet ze niet; op een persoonlijk board alleen jezelf toewijzen; later openbaar maken kan; een bestaand vrij board
  persoonlijk maken kan alleen de maker, zonder kaartjes van of voor collega's en zonder koppelingen naar andere boards.
  **Alle regels staan in `Services/ActToegang.cs`**: een `DispatchProxy` om `IActivityBoardRepository`
  (`ActToegang.Voor(repo, kijker)`), gebruikt door het scherm (`Repo` in ActivityBoard.razor; nooit `RepoRuw`) en de
  API (`Verzoek.Repo`). Hij filtert lijst, zoeken en "open activiteiten van", geeft null of `ActToegangException`
  ("bestaat niet") voor een board of activiteit van een ander (elke methode waarvan de eerste parameter `boardId` of
  `activiteitId` heet), en weigert koppelingen tussen een persoonlijk en een ander board (anders stond de titel daar).
  **Een nieuwe repository-methode met een andere eerste parameter (probleemId, puntId …) wordt niet vanzelf bewaakt.**
  Buiten de repository om: `/activityboard/afbeelding/{id}`, `/bestand/{id}` voor soort 342 en 344 (`MagBestand` in
  Program.cs, `BoardVanBestandAsync`) en de twee bijlage-adressen van de API. API: `POST /boards` met
  `"persoonlijk": true`, en `persoonlijk` in de lijst. Getoetst: 52 controles op de regels met de geheugen-repository
  (scratchpad pdfproef); **niet getest**: het scherm met een ingelogde gebruiker, de SQL van `ZetPersoonlijkAsync` en
  `BoardVanBestandAsync`, en de API tegen de echte database.
- **Bestellingen: artikelen aanmaken van regels zonder MDE-nummer** (wens Peter 3-12-2026, commits `ffff7db`,
  `051ff79`). Knop **Artikelen aanmaken… (n)** boven de regels (`ZonderMdeNummer`: regels met een artikelcode en zonder
  geldig MDE-nummer) opent `Components/BestelArtikelenVenster.razor`: per regel een vinkje, code MDE en omschrijving
  (aan te passen), de prijs en de artikelgroep via de bestaande `GroepenKiezer`; **↓ alle** zet de groep van een regel
  bij alle regels. `Aanmaken` doet per aangevinkte regel: `NieuwArtikelAsync` (merk en code fabrikant leeg: de code op
  de regel is het nummer van de leverancier), `BewaarLeverancierAsync` (leverancier van de bestelling als voorkeur,
  zijn artikelnummer = de artikelcode van de regel, VE 2, 1 per verpakking, prijs en korting van de regel) en het
  MDE-nummer op de bestelregel (`BewaarRegelAsync`). Een fout staat bij de regel (bv. de code bestaat al) en houdt de
  andere niet tegen; alles gelukt = het venster sluit vanzelf (`OpGesloten` met het aantal, het scherm laadt de regels
  opnieuw). Recht: Artikelbeheer of Directie (zonder opent het venster, Aanmaken is grijs). **Door Peter in de
  praktijk bevestigd (3-12-2026, PO-18732, zeven O-ringen).** Niet getest: een bestaande code, het vanzelf sluiten,
  donker thema. Bewust nog niet: een bestaande code meteen koppelen (dat gaat met het vergrootglas op de regel).
  `GroepenKiezer`: het naamvak van een nieuwe groep krijgt meteen de cursor (`_nieuwFocus`, `OnAfterRenderAsync`);
  geldt overal waar de kiezer gebruikt wordt. + Hoofdgroep = hoogste niveau, het + achter een groep = subgroep.
- **Bestellingen: klant en project in de lijst, miniatuur bij een regel** (3-12-2026). Vinkje **Klant en project
  tonen** onder de filters (wens Edwin, commit `91b51e0`): `ZoekAsync` haalt altijd de klant en het project van de
  werkorder in de kop van de bestelling mee (`BestelRegel.Klant`/`Project`/`KlantProject`; regels op een andere
  werkorder tellen niet), met het vinkje aan een derde regel per bestelling (`best-klantproject`); onthouden per
  browser (`mdeOpslag`, sleutel `best-klantproject`). Zoeken zoekt niet op klant of project. **Miniatuur** (wens
  Peter, commit `038b637`): tussen het MDE-nummer en het vergrootglas `img.best-mini` (`artikelfoto/{nr}`, geen foto =
  leeg vakje), bij aanwijzen de foto groot (`_fotoGroot`, hergebruikt `.opbd-groot`, links van de muis); kolom MDE
  8.2rem. Lokaal bekeken met echte bestellingen; donker thema niet.
- **Artikelen: regels uit Inventor (INV) wissen** (wens Peter 3-12-2026, commit `726ea4a`). Tot nu toe had een regel
  met `InventorImport` alleen het label INV. Nu ook een kruisje: in de stuklijst van een artikel
  (`SamenstellingTak`) met een tweede klik ("zeker?", `_zeker`), in Artikelen ▸ Samenstellingen de gewone vraag met de
  waarschuwing erbij (`Wis`). Een nieuwe import zet de regel terug, tenzij het onderdeel in Inventor weg is of
  genegeerd wordt (dummy). Het aantal van een Inventor-regel blijft niet te wijzigen. Kolom `stuk-weg` 4.6rem.
  Niet getest: het wissen zelf.
- **Opbouw: verschillen met de stuklijst** (wens Peter 3-12-2026; stap 4 van het plan, de eenvoudige vorm: alleen de
  stand van nu vergelijken, niets onthouden). `StuklijstVerdeling.Verschillen` (Models/Opbouw.cs, zonder database) geeft
  per artikel een `StuklijstVerschil` met soort `nietinlijst` (in stappen, niet in de stuklijst), `teveel`, `teweinig`
  of `geenstap`; een samenstelling die niet is opengeklapt telt als één regel. `Samenvatting` is de regel voor het
  signaal, `Begonnen` zegt of er al iets in een stap staat. **Signaal**: naast de knop Onderdelen per stap op
  Producten ▸ type ▸ tab Opbouw (`_delenVerschil`, `LaadDelenVerschil` aan het eind van `LaadOpbouw` en na het sluiten
  van het scherm; alleen als er al onderdelen in stappen staan; kost de stuklijstvragen erbij). **In het scherm**: knop
  Verschillen (`_verschilWeergave`) zet links de lijst; te verdelen regels zijn sleepbaar, de andere tonen de stappen
  waar het artikel staat; klik = rechts aanwijzen (`_wijs`, class `wijs`); `UitAlleStappen` haalt een artikel dat niet
  in de stuklijst staat uit alle stappen (tweede klik bevestigt). **Let op**: een onderdeel dat met + rechtstreeks in
  een stap is gezet (niet via links) telt ook als "niet in de stuklijst"; en "nog te verdelen" zegt niet of iets nieuw
  is na een import of gewoon nog niet gedaan; daarvoor is de tweede vorm (hieronder).
  **Tweede vorm (3-12-2026): de stuklijst onthouden.** Tabel **`ProductOpbouwStuklijstStand`** (script
  **`ProductOpbouwStuklijstStand_MariaDB.sql`**, op 3-12-2026 door Peter gedraaid; de tabel was daarna nog leeg, de
  eerste stand komt bij het eerste openen van het scherm na het publiceren): per producttype en artikel het aantal in het hele
  product (`StuklijstVergelijking.Totalen`: aantallen van de samenstellingen erboven vermenigvuldigd, samenstellingen
  tellen zelf mee, afgerond op 3 decimalen); de regel met ArtikelID 0 is de kop (er is een stand). Bewust totalen per
  artikel en niet de structuur: een onderdeel dat naar een andere subsamenstelling verhuist is dan geen wijziging.
  `IOpbouwRepository.HeeftStuklijstStandAsync`/`GetStuklijstStandAsync`/`BewaarStuklijstStandAsync` (vervangt de stand
  van dat type in een transactie). `StuklijstVergelijking.Wijzigingen` geeft per artikel nieuw, aantal gewijzigd of
  vervallen. **De eerste stand komt vanzelf** bij het openen van het scherm (`LaadStand(eersteKeerVastleggen: true)`):
  dat is een schrijfactie bij openen, dus lokaal testen met de tabel erbij schrijft naar productie. Daarna alleen met
  "Gezien, vastleggen" (`LegVast`). In de weergave Verschillen staat het blok "Gewijzigd in de stuklijst sinds ..."
  bovenaan, en een verschilregel krijgt een oranje chip als het artikel gewijzigd is. Het signaal op de tab
  (`_delenGewijzigd`) verschijnt alleen als er een stand is. **Niet getest**: alles met deze tabel (hij bestond bij het
  bouwen nog niet; daarna bewust niet lokaal geopend, want dat schrijft de eerste stand naar productie) en het rekenwerk van `Totalen`/`Wijzigingen` op echte gegevens; alleen de build. **Bekeken lokaal (3-12-2026, echte gegevens MPR-1, alleen kijken)**: het signaal, de lijst (56
  verschillen), het aanwijzen. **Niet getest**: slepen vanuit de lijst, Uit alle stappen halen, een echte nieuwe
  import, donker thema.
- **Opbouw: onderdelen per stap** (wens Peter 2-12-2026; stap 3 van het plan voor de werkinstructie). Scherm
  `Components/OpbouwOnderdelenVenster.razor` (bijna schermvullend, `.opbd-*`), geopend met de knop "🧩 Onderdelen per
  stap…" op Producten ▸ type ▸ tab Opbouw (`_delenOpen`). Links de stuklijst van `ProductNaam.ArtikelId`
  (`IOpbouwRepository.GetStuklijstBoomAsync`: ArtikelSamenstelling laag voor laag, alleen lezen; MPR-1 = artikel 52889,
  12 regels waarvan 5 samenstellingen, 74 regels een niveau dieper), rechts de opbouwboom met per stap de regels.
  Eén tabel **`ProductOpbouwOnderdelen`** (script **`ProductOpbouwOnderdelen_MariaDB.sql`**, door Peter gedraaid op 2-12-2026):
  ProductNameID, OpbouwStapID (NULL = links: een extra onderdeel dat niet in de stuklijst staat, of gereedschap/
  hulpstuk dat klaarstaat), ArtikelID, Aantal, Soort onderdeel/gereedschap/hulpstuk, Volgorde. **De koppeling is op
  artikel**: `StuklijstVerdeling` (Models/Opbouw.cs, zonder database) haalt wat in de stappen staat van boven naar
  beneden van de stuklijstregels af; een samenstelling die als geheel in een stap staat neemt zijn onderdelen voor dat
  aantal mee, losse onderdelen maken de samenstelling klaar als alles eronder verdeeld is; wat in stappen staat maar
  niet (of minder) in de stuklijst komt in `Teveel` (de basis voor stap 4, vergelijken na een Inventor-import).
  Slepen met de sleepgebeurtenissen van de browser via Blazor (`@ondragstart`/`@ondrop`, `@ondragover:preventDefault`;
  geen eigen JavaScript, dus niet voor Firefox getoetst; rechts alleen aan de greep ⠿, wens Peter): op een stap = achteraan, op een regel = ervoor; hetzelfde
  artikel in dezelfde stap wordt samengevoegd; gereedschap en hulpstukken worden niet verbruikt (aantal telt niet).
  Bij het exemplaar: `OpbouwLijst.StapDelen` toont ze onder de stap (alleen lezen; de monteur vinkt geen onderdelen
  af). Op een miniatuur staan toont de artikelfoto groot bij de muis (`_groot`, `.opbd-groot`, `artikelfoto/{id}`; niet
  tijdens het slepen). De 24 stappen van de mechanische opbouw van de MPR-1 (Sjoerd, 2-12-2026) staan in
  **`ProductOpbouw_MPR1_MechanischeOpbouw_MariaDB.sql`** (door Peter gedraaid op 2-12-2026; drie subfases onder
  "Mechanisch opbouwen": Base, Joint 1, Joint 2 en spindel; voegt alleen toe).
  **Stand 3-12-2026** (met leesvragen nagekeken): de tabel staat er (10 kolommen, FK naar de stap met CASCADE), de
  subfases hebben 3, 5 en 16 stappen (OpbouwStapID 66-94, alle verplicht, subfases op volgorde), de proefstappen
  Test1/test10 staan niet meer onder de fase, en er staan al 35 regels in `ProductOpbouwOnderdelen`: Peter gebruikt
  het scherm ("Super wat er nu staat!").
  **Bekeken lokaal door mij**: alleen de build, de knop en dat het scherm opent (toen nog zonder tabel).
  **Niet door mij getest**: slepen, aantallen, volgorde, toevoegen, de greep, de grote plaatjes, de weergave bij het
  exemplaar en het rekenwerk van `StuklijstVerdeling` op echte gegevens; Firefox.
  **Geparkeerd (2-12-2026)**: de opbouw koppelen aan het 3D-montagebestand `M-Pede_montage_1_12.html` (23 stappen met
  sleutels `BASE-010`, `J1-030`, `J2-150`; secties gelijk aan de drie subfases; de eindstop-stap ontbreekt daar).
  Alleen onderzocht en voorgesteld (sleutel per stap, animatie bij de stap, tekst overnemen, vergelijken bij een
  nieuwe versie). Open vragen: wie maakt het bestand en waarmee, en wat is leidend, de animatie of de opbouw. **Bewust nog niet**: een opmerking per regel (de kolom is er),
  slepen terug naar links (✕ doet hetzelfde), meer regels tegelijk slepen.
- **Opbouw: invullen bij een stap en controlepunten** (wens Peter 2-12-2026; stap 1 en 2 van het plan voor de
  werkinstructie, zie hieronder wat nog komt). **Attribuut bij een stap**: `ProductNameAttributes.FaseStapID` mag nu
  ook een stap zijn (geen nieuw script); Producten ▸ type ▸ Attributen, kolom "Invullen in fase of stap" (de stappen
  ingesprongen onder hun fase, `StapPad`), `FaseVan` geeft dan "2 · Fase › stap" en het attribuut staat op Info op
  slot. `OpbouwLijst`: attributen waarvan de FaseStapId ergens in de boom zit; onder de stap `StapInvullen`
  (`AttribuutRij` is gedeeld met de fase), `StapOntbreekt(s)` houdt het vinkje tegen (ook in `Vink`), wat aan een
  subfase hangt telt in `OntbreektIn` van de hoofdfase, historie met de hoofdfase (`FaseIdVan`). **Controlepunten**:
  tabellen `ProductOpbouwControlepunten` (bij een stap: Naam, Soort getal/janee/keuze/tekst, Eenheid, Min, Max,
  Keuzes, Verplicht, Toelichting) en `ProductOpbouwControlewaarden` (per exemplaar; een lege waarde = regel weg),
  script **`ProductOpbouwControlepunten_MariaDB.sql`** (gedraaid 2-12-2026, nagekeken; zonder de tabellen is de menukeuze grijs met
  de naam van het script). Model `OpbouwControlepunt`/`ControleSoort` in `Models/Opbouw.cs` (`Beoordeel`,
  `HoudtTegen`, `GrensTekst`; een getal mag met komma of punt), `IOpbouwRepository` (`HeeftControlepuntenAsync`,
  `GetControlepuntenAsync`, `BewaarControlepuntAsync`, `VerwijderControlepuntAsync`, `ZetControlewaardeAsync`).
  Beheer in `OpbouwBoomBewerker` (rechtermuisknop op een stap ▸ Controlepunten…, regeltje `boomb-punten` zoals de
  documenten, vlag "✓ n"); invullen in `OpbouwLijst.ZetControle`: de waarde wordt altijd bewaard, ook als hij niet
  goed is, met een historieregel (uitkomst goed/fout); een stap die al af was en nu niet meer klopt gaat weer open.
  Bij "Terug naar een fase" blijven attributen en controlewaarden staan. **Bekeken lokaal**: de build, het menu
  (grijs zonder tabellen) en de opbouwtab van een exemplaar. **Niet getest**: alles wat de tabellen nodig heeft
  (beheer, invullen, tegenhouden, historie) en een attribuut aan een stap bij een exemplaar (MPR-1 heeft geen
  attributen; koppelen is schrijven). **Bewust nog niet**: foto bij een controlepunt, bevestigen door een tweede
  persoon, een overzicht van meetwaarden over exemplaren. **Volgende stappen van het plan**: 5 = animaties en koppeling met
  Test PCB (3 = het sleepscherm en 4 = de verschillen met de stuklijst, zie hierboven).
- **Kleine verbeteringen 2-12-2026** (wensen Peter, commit `bff1d2b`): **Planning**: de lineaal (`.plb-lineaal`) kreeg
  `bottom: 0` van een bord dat zelf schuift en stopte dus onderaan het scherm; `mdePlan.lineaal` (App.razor) zet nu
  de hoogte op `bord.scrollHeight` (eerst op 0, anders meet hij zichzelf mee), en de knop Lineaal is paars zolang hij
  aan staat (`.plb-pagina button.klein.actief`; lokaal bekeken). **PO's van klanten**: kolom Klant 28 -> 18 rem,
  "Term." heet Termijnen (6,5 rem), `.po-lijst` min-width 92 -> 86 rem (niet bekeken: Financiën is lokaal afgeschermd).
  **Inventor-boom**: `td.ib-onderdeel` max-width 34 rem met "…", de hele tekst in het wolkje. **Verbeterverzoeken**:
  status Bezig = `tr.verbeter-bezig` (lichtgroen, ook de gespreksregel; `verbeter-uitgelicht` gaat voor). **Licenties**:
  infoteken `button.lc-i` bij het serienummer van Joint3 in Nieuwe licentie (punt van Arnold). De laatste drie zijn
  niet in de browser bekeken. Nog te doen door de gebruiker: werkplek-agent 1.28.0 bouwen en uitrollen.
- **Kerst** (idee van Peter, 2-12-2026): van **1 december t/m 1 januari** (`html.kerst-tijd`, gezet in het
  hoofdscript van `App.razor`; `localStorage` `kerst-test` = 1 toont het ook daarbuiten) en **standaard aan**
  (`html.kerst`; uit met het vlokje ❄ naast de themaknop, `localStorage` `kerst` = uit, per browser).
  `wwwroot/kerst.js`: sneeuw (een doek, `pointer-events: none`), de schakelaar, en de lampjes knipperen als er een
  `.melding.ok` verschijnt (MutationObserver). Muts op het logo en de slinger onder `.shell-top` zijn alleen CSS
  (`html.kerst …` in app.css). **De verstopte kerstman**: `Services/Kerstman.cs` (singleton; pagina en plek van de
  dag volgen uit de datum, `PaginaVan`/`PlekVan`, lijst van menupagina's waar iedereen bij kan) en
  `Components/KerstmanSpel.razor` in de bovenbalk van `MainLayout` (tellertje "🎅 n", het mannetje `km-plekN` met
  `position: fixed`, venster met de vondsten van vandaag en de stand). Meedoen kan wie als zichzelf is ingelogd,
  niet op een gedeelde werkplek. Tabel `KerstVondsten` (**`KerstVondsten_MariaDB.sql`**, gedraaid 2-12-2026); zonder de
  tabel of met `Kerst:Geheugen` alleen in het geheugen van de app. Lokaal bekeken in geheugenmodus; **niet
  getest** met de echte tabel, een echte login, twee mensen tegelijk en de animatie van de lampjes.
- **Wiki, fase 1** (opzet van Freek, prototype `wiki_prototype.html` buiten de repo; 25-11-2026; script
  **`Wiki_MariaDB.sql`**, zelf draaien): menu **Wiki** (`/wiki`, `Components/Pages/WikiPagina.razor`,
  `Services/Wiki.cs`, singleton; `Wiki:Geheugen` = alles in het geheugen). **Besluiten gebruiker:** de database is
  leidend voor medewerkers en projecten (niet de Excel-bestanden uit het prototype), review komt later. Ruimtes
  (`WikiRuimtes`, 8 uit het prototype) als **boom** (wens gebruiker 25-11-2026): `OuderID` = de ruimte erboven,
  hoogstens `Wiki.MaxDiepte` (8) lagen; de naam is uniek per ouder (in de app bewaakt, de unieke index op Naam is weg).
  Zijbalk met pijltjes (`_open`, het pad naar wat open staat klapt vanzelf uit), tellers = de ruimte plus alles
  eronder, subruimtes als tegels in de ruimte, kruimelpad, en overal het pad "Software › PLC" (`Pad`). Ruimtes
  toevoegen en wijzigen gaat met de **rechtermuisknop op de plek zelf** (wens gebruiker 25-11-2026; de losse knoppen
  zijn weg): op een ruimte in de zijbalk of op een tegel = subruimte eronder, ruimte ernaast, nieuw artikel, naam/icoon/
  omschrijving; op de lege plek onder de boom (`.wk-boom`, niet op het zoekvak) = nieuwe ruimte. Zonder script:
  `@oncontextmenu` met `preventDefault` alleen voor wie mag schrijven, het menu (`.wk-menu`) op `ClientX/Y` met een
  doorzichtig vlak erachter dat het sluit. Voor elke schrijver. **Ruimte verslepen** (wens gebruiker 25-11-2026):
  de tak in de zijbalk is `draggable`; op een andere ruimte = eronder hangen, op de lege plek van `.wk-boom` (loopt
  door tot onderaan) = bovenaan (`Wiki.VerplaatsRuimteAsync`: niet in zichzelf of een eigen subruimte, niet dieper dan
  `MaxDiepte`, naam uniek op de nieuwe plek, achteraan bij de nieuwe buren). **Volgorde**: boven elke tak staat een
  smalle strook (`.wk-tussen`); daarop loslaten = vóór die ruimte, zelfde ouder (`VerplaatsRuimteAsync(id, ouder,
  voorId)`, nummert de buren opnieuw 10, 20, …). Achteraan zetten = op de ouder of op de lege plek loslaten. **Ruimte wissen** (menu ▸ Wissen…, alleen aan als hij leeg is): `VerwijderRuimteAsync` haalt de regel echt
  weg en weigert als er nog een subruimte of een artikel in staat, ook een inactief. **Iconen**: `WikiRuimtes.Icoon`
  is een emoji of de naam van een Lucide-icoon uit de set van de app (`SnelIconen`, bv. `circuit-board` voor een
  printplaat; hoogstens 16 tekens, de kolombreedte); `Ico()` tekent hem. Kiezen in het venster van de ruimte, met
  zoeken (ook Nederlands: printplaat, tandwiel).
  **Een artikel verplaatsen = de regel slepen** naar een ruimte in de zijbalk of naar een tegel (wens gebruiker
  25-11-2026): `draggable` op de `<tr>`, `@ondragstart`/`@ondragend` zetten `_sleept`, het doel heeft
  `ondragover="event.preventDefault()"` (gewone browsercode), `@ondragenter` (`_sleepDoel`, gestippelde rand) en
  `@ondrop` → `Wiki.VerplaatsAsync` (alleen `RuimteID`, geen nieuwe versie). `setData` voor Firefox staat als gewone
  `ondragstart` op de `<table>`: op dezelfde tag als `@ondragstart` mag niet (RZ10008).
  **Versies achter een knop** (🕘 Versies n in de kop; `VersiesOpen`): dicht = het artikel over de volle breedte; bij
  het sluiten terug naar de geldende versie. De cursor staat bij een nieuwe ruimte, ruimte wijzigen en een nieuw
  artikel meteen in het eerste veld (`_focusNa` + `OnAfterRenderAsync`). Zonder de kolom `OuderID` (script niet opnieuw gedraaid, `BoomMogelijkAsync`) blijft het een platte
  lijst. Ruimtes met artikelen in
  markdown (`WikiArtikelen`: sectie, tags, optioneel `ProjectID`). Elke keer opslaan = een regel in `WikiVersies`;
  terugzetten = de oude titel en tekst als nieuwe versie; weghalen = `Actief` 0. **De tekst staat in de database**
  (anders dan Claude Shares) zodat zoeken een gewone LIKE-query is; bijlagen en plaatjes in de filestore, **soort 346**
  (MasterID = artikel), getoond via `GET /wiki/bijlage/{id}` (een niet-plaatje altijd als download). **Een bijlage
  wissen** (wens gebruiker 25-11-2026): rechtermuisknop op de bijlage ▸ Wissen…, na `mdeBevestig`; het bestand gaat
  echt weg (`Wiki.BijlageVerwijderAsync`, alleen als hij bij dit artikel hoort) — het enige in de wiki dat verdwijnt. Een
  **HTML-bijlage bekijken** (wens gebruiker 25-11-2026): `GET /wiki/bijlage/{id}/voorbeeld` geeft het bestand als
  pagina met de kop `Content-Security-Policy: sandbox allow-scripts; default-src 'none'; …` (`WikiApi.VoorbeeldBeleid`):
  eigen script en opmaak werken, maar het bestand heeft een afgesloten herkomst (geen cookies, geen opslag, geen
  verzoeken naar de app of naar buiten, niets van buiten laden). De pagina toont het in een `<iframe sandbox="allow-scripts">`
  onder het artikel (knop Bekijken) of los in een tabblad; de kop beschermt ook daar. Hangt er precies één
  HTML-bestand aan, dan staat het bij het openen meteen in beeld (`ToonEnigeHtml`), en een artikel zonder tekst toont
  geen leeg tekstvak. Nooit `allow-same-origin`
  toevoegen: dan kan een geüpload bestand als de app handelen. Los geopend getoetst (cookie, localStorage en fetch
  geweigerd); **het kader zelf is niet gezien**, want de ingebouwde testbrowser blokkeert frames (ERR_BLOCKED_BY_CLIENT). Opslaan met
  versiecontrole: `UPDATE ... WHERE Versie = @v`, anders `WikiConflictException`. Verwijzen: `[[Titel]]` of
  `[[Titel|tekst]]` (`Wiki.MetVerwijzingen`, onbekende titel = tekst met "(?)"). Opmaak:
  `ActMarkdown.Html(..., document: true, wiki: true)` laat alleen de eigen adressen `wiki?artikel=n` en
  `wiki/bijlage/n` als interne link of plaatje toe; de rest volgt de regels van het board (geen HTML, geen plaatjes
  van buiten). Wat open staat volgt uit het adres (`?ruimte=`, `?artikel=`). Lezen: iedereen. Schrijven, inactief
  zetten en terugzetten: elke aangemelde medewerker (`MagSchrijven`; keuze van mij, niet gevraagd). De opmaak leunt op
  `.cs-…` van Claude Shares plus `.wk-…`. **Nog niet** (volgende fasen): medewerkerpagina's met competenties,
  projectproces en lessons learned, review, zoeken via Ctrl+K en in PDF-bijlagen, ruimtes beheren op het scherm,
  een bijlage weghalen, artikelen tonen op de projectpagina (`Wiki.VanProjectAsync` bestaat al), Claude Shares erin
  opnemen. **Niet getest:** tegen de echte tabellen en filestore, de conflictmelding, het kiezen van een project.
- **Beheer ▸ Systeem ▸ Backups (NAS)** (wens Directie, 25-11-2026; script **`NasBackups_MariaDB.sql`**, zelf
  draaien): Hyper Backup op de Synology NAS (DSM 7.4.1) meldt elke uitkomst zelf via een webhook op
  `GET/POST /api/nas-melding` (`Services/NasBackups.cs`, `NasBackupsApi`). Geen login maar een sleutel
  (`NasBackup:Sleutel`, kop `X-Sleutel` of `?sleutel=`; leeg of korter dan 12 tekens = meldpunt uit, 404), zoals
  `/api/computer`. De tekst van DSM is vrije tekst (NL of EN): `NasBackups.TekstUitAsync` haalt hem uit query,
  formulier, JSON of de kale inhoud; de taak = de langste taaknaam die in de tekst staat (`NasBackupTaken.Naam` =
  de naam in Hyper Backup), de uitkomst = trefwoorden in `NasUitkomst.Lees` (mislukt/deels/onderbroken = melding;
  integriteitscontrole en versies opruimen tellen niet als geslaagde backup). Melding = bel van iedereen met Directie,
  soort `backup` (`NasBackups.MeldDirectieAsync`). `NasBackupWaker` (elk kwartier, `NasBackup:Aan`, lokaal uit) meldt
  een keer per dag als een taak langer dan `MaxUren` (30) geen "gelukt" kreeg; telt vanaf `LaatstGelukt`, of vanaf
  het aanmaken van de taak (dus ook als de webhook nooit iets stuurt). Pagina `NasBackupsPagina.razor` (alleen
  Directie): taken (naam, uren, bewaken; niet verwijderen), berichten, een proefvak (niets bewaard) en de uitleg voor
  DSM. `NasBackup:Geheugen` = alles in het geheugen en meldingen alleen op het scherm. **Niet getest tegen de echte
  NAS**: de trefwoorden zijn op aangenomen DSM-teksten gebaseerd; pas `NasUitkomst.Lees` aan op wat er binnenkomt.
- **Recht Netwerk**: script **`Netwerk_MariaDB.sql`** (zelf draaien) voegt `Werknemers.Netwerk` toe; vinkje bij
  Werknemers ▸ Rechten (`WerknemerVelden`). `HuidigeGebruiker.MagNetwerk` = Netwerk of Directie, **zonder** de
  uitzondering "niet gekoppeld" die Fusion heeft, en "Netwerk" staat in `NietOpWerkplek` (op een gedeelde pc altijd
  dicht). Menu: Beheer ▸ Systeem ▸ Netwerk (IP-adressen), `Module.razor` en `MainLayout` kennen het recht; de pagina
  controleert het zelf nog eens.
- **Ook onder Tools ▸ Netwerk** (vraag gebruiker zelfde dag: "Gerard heeft het recht, kan hij ook in Beheer?"): nee,
  het menu Beheer is alleen zichtbaar met `Mag("Beheer")` of Directie, en de kolom `Beheer` bestaat niet in Werknemers,
  dus in de praktijk alleen Directie. Daarom staat het scherm ook als module `netwerk` onder Tools (eigen adres
  `/beheer/netwerk`, zichtbaar met `MagNetwerk` via een eigen regel in `ModuleZichtbaar`). Het adres is hetzelfde.
- **Wachtwoorden alleen Directie**: `INetwerkRepository.AdressenAsync` leest het wachtwoord nooit mee (alleen of er een
  is); `WachtwoordAsync(id)` haalt er één op als iemand van de Directie op Tonen klikt, en dat komt met naam en adres
  in het logboek van de app. Alleen Directie ziet het wachtwoordveld in het bewerkvenster (leeg laten = ongewijzigd,
  vinkje wissen). **Opmerkingen**: in Access stonden daar soms wachtwoorden in ("Wifi pass …", "ww …", "Sleutel: …");
  `Netwerk.LijktGeheim` (woorden als pass, wachtwoord, ww, sleutel, pin, code, key) schermt zo'n opmerking af voor wie
  geen Directie is: niet getoond, niet doorzocht, en bij opslaan blijft hij zoals hij was. Het is een vuistregel op
  woorden.
- **Scherm** `Components/Pages/NetwerkPagina.razor` (`/beheer/netwerk`): per groep de adressen op volgorde van adres,
  chips per groep met aantal, zoeken op woorden, het adres is een link als er een webserverpoort is, labels "buiten
  bereik" en "dubbel"; klik op een regel = bewerken (adres moet geldig IPv4 en uniek zijn, omschrijving verplicht),
  "eerste vrije" adres van de groep als voorstel (`Netwerk.EersteVrije`), venster Groepen (meteen bewaren; verwijderen
  alleen als de groep leeg is). Bijwerken mag iedereen met het recht; dat is een keuze van mij, de gebruiker vroeg om
  "zien".
- Lokaal `Netwerk__Geheugen=true`: de lijst wordt één keer echt gelezen (zonder wachtwoorden) en daarna alleen in het
  geheugen bijgewerkt. Getest zo, als niet-Directie (recht tijdelijk open en teruggezet): lijst en groepen, wachtwoorden
  dicht, drie opmerkingen afgeschermd, nieuw adres met eerste vrije (172.16.2.10), fout zonder omschrijving, opslaan,
  zoeken, een afgeschermde opmerking in het venster, het venster Groepen. **Niet getest:** de weergave als Directie
  (Tonen, kopiëren, wachtwoord wijzigen), echt schrijven in de database, en het vinkje bij Werknemers.

## Activity board: afvinklijst (20-11-2026, onderdeel 1 van 3 uit Gerards prompt)

Gerard leverde `prompt-activityboard-uitbreiding.md` (overzetten van de Notion-database "Robot Software"): afvinklijsten,
Markdown in de tekstvelden, koppelingen tussen kaartjes; los op te leveren in die volgorde. Besluiten gebruiker op het
plan: geen logboek per kaartje (bij een punt wie en wanneer is genoeg), **bestaande tekst blijft ongemoeid** (onderdeel
2 krijgt dus een vlag per kaartje of veld "met opmaak"), handmatig testen (geen testproject), via de API mogen punten en
koppelingen weg, en de handleiding beheert Gerard zelf (de gebruiker stuurt hem `ActivityBoard-API.md` en `SKILL.md`).
Alle drie de onderdelen zijn gebouwd; onderdeel 2 en 3 staan hieronder.
- **Statuslijsten** (idee van Arnold, 24-11-2026; script `ActivityBoard_Statuslijsten_MariaDB.sql`): eigen tabblad
  `status` op het board (`Weergaven`), knop ▦ + Statuslijst naast + Activiteit (`_statusNieuw` → `NieuwVragen`). Keuzes gebruiker: eigen
  tabblad (geen kaartje), vaste statussen (`ActCelStatus`: todo, bezig, testen, klaar), per cel wie en wanneer, een
  opmerking per rij, los van de activiteiten. `Services/ActStatuslijsten.cs` (singleton; tabellen
  ActivityBoardStatuslijsten/-StatusKolommen/-StatusRijen/-StatusCellen; kopjes zijn rijen met `IsKop`, zoals de
  afvinklijst; met `ActivityBoard:Geheugen` in het geheugen) en `Components/ActStatuslijstenPaneel.razor` (alles meteen
  bewaard via `Doe`, daarna opnieuw lezen; `OpGewijzigd` = `Meld`, en `HerlaadAsync` van het board roept `Herlaad` van
  het paneel aan). Een lege cel toont "todo" (vaag) en staat niet in de database. Een kolom leegmaken = verwijderen (na
  een vraag). Nog niet: volgorde van rijen en kolommen wijzigen, de API.
- **Afbeeldingen bij de tekstvelden** (punt van Arnold, 24-11-2026; script `ActivityBoard_Afbeeldingen_MariaDB.sql`):
  `Services/ActAfbeeldingen.cs` (singleton, los van `IActivityBoardRepository`): bestand in de filestore (soort **344**,
  MasterID = activiteit), tabel `ActivityBoardAfbeeldingen` voor veld (`ActTekst`-kolom), titel en commentaar; met
  `ActivityBoard:Geheugen` alles in het geheugen. Adressen `POST /activityboard/afbeelding?activiteit=&veld=` (multipart,
  alleen png/jpg/gif/webp/bmp tot 20 MB) en `GET /activityboard/afbeelding/{id}`. `activityboard.js` vangt het slepen
  van bestanden: op `.ab-tveld[data-veld]` in de pop-up meteen uploaden, op een `.ab-kaart` eerst `AfbeeldingOpKaart`
  (het scherm vraagt het veld, dan `mdeAb.stuurWacht`), daarna `AfbeeldingenGewijzigd`. Elders op het board is loslaten
  geblokkeerd (anders opent de browser het plaatje). Pagina: `_afb` (per activiteit, geladen in `LaadBijlagen`), lijstje
  rechts naast elk veld (`.ab-veldrij`), kijkvenster (`_afbOpen`: ‹ › en pijltjes over alle afbeeldingen van de
  activiteit, dubbelklik of ✎ = titel/commentaar, verwijderen), chip 🖼 n op het kaartje. Zonder het script werkt het
  board zonder afbeeldingen. Een activiteit verwijderen ruimt de afbeeldingen (nog) niet op; niet in de API. **Plakken met Ctrl+V** (wens gebruiker,
  zelfde dag): `paste`-luisteraar in `activityboard.js`, alleen met de pop-up open en een plaatje op het klembord; doel =
  het `.ab-tveld` van de focus (het vakje `.ab-afb` heeft daarvoor `tabindex`), anders dat onder de muis, anders de
  vraag onder welk veld. Een schermafdruk ("image.png") krijgt de naam "plaatje <datum tijd>".
- **Afvinklijst slepen deed niets** (melding Arnold, 24-11-2026): `@ondragover:preventDefault` zonder handler annuleert
  dragover niet, dus de browser liet nooit loslaten toe. Nu doet `activityboard.js` dat (dragstart op `.ab-pgreep` zet
  een eigen gegevenssoort, dragover op `.ab-punt/.ab-pkop/.ab-pnieuw` annuleert en zet `.ab-pdoel`); het loslaten zelf
  blijft `@ondrop` in de pagina. Alt+pijl werkte al.
- **Snelknop + Ik** (punt van Arnold, 24-11-2026): in de pop-up bij Toegewezen aan, voor de keuzelijst; alleen als je
  kiesbaar bent (`IkKiesbaar`) en er nog niet op staat. Doet hetzelfde als jezelf kiezen in de lijst.
- **Afgeleide prioriteit** (punt van Kees, 23-11-2026): blokkeren bestond al als koppeling ("hangt af van" /
  "blokkeert"). `ActPrioriteit.Afleiden(activiteiten)` zet `Activiteit.AfgeleidePrioriteit`/`AfgeleidVan` (niet bewaard):
  wie iets blokkeert dat nog niet klaar is, telt minstens zo zwaar (`TelPrioriteit`); werkt door over een keten. Draait
  bij het laden (beide repositories, dus ook de API: `afgeleidePrioriteit`, `afgeleidVan`) en bij elke render van het
  bord. Kaartje: chip "Hoog ↑" met uitleg (`PrioTip`), ook in de pop-up; Op prioriteit sorteert op `TelPrioriteit`.
  `ActKoppeling.AnderPrioriteit` komt uit de query (voor een kaartje op een ander board); een koppeling die net in de
  pop-up naar een ander board is gelegd heeft hem pas na opnieuw laden. De tabelweergaven en Excel tonen de eigen
  prioriteit.
- **Aangemaakt en Aangepast op één regel** (wens gebruiker, zelfde dag): in de pop-up heet Initiator nu Aangemaakt, met
  naam en datum achter elkaar (`.ab-wiewanneer`, `.ab-wanneer`); Aangepast staat er direct onder in dezelfde vorm. De
  losse regels Gemaakt op, Aangepast op en Aangepast door zijn weg. De kolom in de tabelweergaven en de Excel-export
  heet nog Initiator.
- **Aangepast op / door** (punt van Kees, 23-11-2026): `Activiteit.GewijzigdOp` en `GewijzigdDoor` uit de bestaande
  kolommen `last_updated` en `GewijzigdDoor` (geen script). In de pop-up onder Gemaakt op; in de API `gewijzigdOp` en
  `gewijzigdDoor`. Het opnieuw nummeren van een vak bij slepen houdt `last_updated` nu vast (`last_updated =
  last_updated`), anders leek elke kaart in dat vak aangepast. `SchrijfTerug` zet na een eigen wijziging tijd en naam
  meteen in de open pop-up. Let op: een punt afvinken of een koppeling leggen telt ook als aanpassing.
- **Op prioriteit** (punt van Kees, 23-11-2026): knop naast Markeren, alleen in Kanban. Aan = elk vak gesorteerd met
  `OpPrioriteit` (Hoog, Gemiddeld, Laag, zonder; daarbinnen `OpVolgorde`), uit = de eigen volgorde. Per pc onthouden
  (`mdeOpslag` "ab-opprio"). Er wordt niets bewaard: het is alleen de weergave. Let op: wie met de knop aan een kaart
  binnen een vak versleept, legt de volgorde vast zoals hij dan in beeld staat (dus op prioriteit).
- **Uitleg achter een vraagteken** (wens gebruiker, zelfde dag: "minder tekst op beeld"): in de linkerkolom van de pop-up
  staat de uitleg bij Benodigde tijd, Kaartnummer en Opmaak niet meer als `.ab-hint` onder het veld maar in
  `Uitleg(tekst)` (een `RenderFragment`): een rondje met ? en een wolkje dat met alleen CSS verschijnt bij wijzen, klikken
  (focus) of Tab (`.ab-uitleg`, `.ab-uitleg-tekst`). Gebruik dit ook voor nieuwe uitleg in de pop-up. Ook de zes
  tekstvelden: de hulptekst (`ActTekst.Velden.Hulp`) staat achter een vraagteken naast de naam en niet meer als
  voorbeeldtekst in het vak ("lege vakken hebben de voorkeur"). De Markdown-regel onder een tekstvak dat je bewerkt is
  gebleven. Bekeken in de browser: wolkje bij wijzen en bij klikken.
- **Onderdeel 3, koppelingen tussen kaartjes** (zelfde dag), ook tussen twee boards. Script
  **`ActivityBoard_Koppelingen_MariaDB.sql`**: `ActivityBoardKoppelingen` (VanID, NaarID, Soort afgesplitst / hangtaf /
  zieook; beide kanten cascade, dus een verwijderde kaart neemt zijn koppelingen mee en ongedaan maken zet ze niet
  terug). Eén rij per koppeling; `ActKoppeling` is de koppeling gezien vanaf één kaart (`Heen` = de van-kant),
  `ActKoppelSoort.Keuzes` de vijf namen (afgesplitst van / opgesplitst in, hangt af van / blokkeert, zie ook).
  `LaadAsync` leest ze van beide kanten met titel, status en boardtitel van de ander (`BoardKolommen` + `LeesBoard`,
  met dezelfde rk/wk-delen als het board zelf). `NieuweKoppelingAsync` geeft een bestaande terug en weigert zichzelf en
  dezelfde soort andersom (`InvalidOperationException` met de reden). `ZoekActiviteitenAsync` zoekt op nummer of titel
  over alle boards. Scherm: in de linkerkolom van de pop-up "Koppelingen" met per koppeling soort, link
  (`activityboard/{board}?kaart={id}`), status en board, kruisje om te ontkoppelen, en "+ koppelen" (soort kiezen,
  zoeken, Enter of klikken); op het kaartje `⛔ wacht` als hij afhangt van een kaart die niet klaar is
  (`Activiteit.Geblokkeerd`). Staat de andere kaart op een ander board, dan krijgt dat board ook een live-melding.
  De functies in het scherm heten `KaartKoppel…` omdat `Koppel…` al van het board aan een project is. `#123` in een
  tekst met opmaak wordt een link `activityboard?kaart=123` (`ActMarkdown`, niet in code, links of midden in een woord).
  API: `koppelingen` en `geblokkeerd` in de uitvoer, `POST /activiteiten/{id}/koppelingen` {soort, naar} en
  `DELETE /activiteiten/{id}/koppelingen/{koppelingId}`. Getest (geheugen, `abkop-test.py`): de drie soorten van beide
  kanten, twee boards, dubbel, andersom, onbekende kaart, zichzelf, onbekende soort en veld, geblokkeerd aan en uit na
  oplossen, ontkoppelen; in het scherm koppelen met zoeken en Enter, de chip op het kaartje, doorklikken naar het
  andere board, ontkoppelen aan beide kanten, en de #-links. Niet getest: de echte tabel en `ZoekActiviteitenAsync`
  tegen de database.
- **Onderdeel 2, opmaak (Markdown) in de zes tekstvelden** (zelfde dag). Omdat bestaande tekst ongemoeid moest blijven:
  een vlag per kaartje, kolom `Opmaak` (script **`ActivityBoard_Opmaak_MariaDB.sql`**, bestaande rijen 0). Nieuwe
  kaartjes uit het scherm en de API krijgen 1 (`_metOpmaak` / `OpmaakAanwezigAsync`; zonder kolom blijft alles plat);
  in de pop-up staat het vinkje Opmaak, in de API het veld `opmaak` (aanmaken en PATCH, terug in GET).
  `Services/ActMarkdown.cs` maakt de HTML met Markdig: `DisableHtml`, een enkele regelovergang = regelovergang,
  autolinks, tabellen; een link mag alleen naar http/https/mailto (anders wordt het de tekst), een plaatje wordt een
  link, links krijgen `target=_blank rel=noopener noreferrer`. **Valkuil:** `Inline.ReplaceBy(x)` neemt standaard de
  kinderen mee (dubbele tekst); `copyChildren: false`. Scherm: met opmaak en tekst staat het veld opgemaakt in beeld
  (`.ab-md`), ✎ bewerken of dubbelklik maakt er een tekstvak van met de cursor achteraan (`_bewerkVeld`,
  `_focusNa = "eind:#…"` → `mdeAb.focusEind`) en een regel uitleg; verlaten = weer opgemaakt. Een leeg veld is meteen
  een tekstvak. Zonder opmaak is het veld het tekstvak van altijd. Bij verversen door een collega of de API gaan nu
  ook de teksten mee, behalve het veld waar je in typt. Getest (geheugen, proefsleutel, `abmd-test.py` in de
  scratchpad): kopjes, lijsten, code, codeblok, links en regelovergangen; kwaadaardige invoer (`<script>`,
  `<img onerror>`, `javascript:`- en `data:`-links, autolink, verwijzingslink, HTML-link met onclick, een aanhalingsteken
  in een adres) voert niets uit en laat geen script, plaatje of gebeurtenis in de pagina achter; bewerken met echte
  klikken en typen; een kaartje zonder opmaak toont de ruwe tekst en het vinkje zet het aan en uit. Niet getest: de
  echte kolom.
- Script **`ActivityBoard_Checklist_MariaDB.sql`** (zelf draaien): `ActivityBoardChecklist` (PuntID, ActiviteitID met
  cascade, IsKop, Tekst 500, Klaar, KlaarOp, KlaarDoor, Positie). Zonder script: geen lijst in het scherm, en de API
  zegt dat hij er nog niet is (`ChecklistAanwezigAsync`, alleen 'ja' onthouden).
- **Model**: `ActPunt` (kopje of punt) en `Activiteit.Checklist` als één lijst op volgorde; de punten onder een kopje
  zijn de regels tot het volgende kopje (`ActPunt.Groepen`). `Kopie()` neemt de lijst mee, dus ongedaan maken van een
  verwijderde activiteit zet ook de lijst terug (`NieuweActiviteitAsync` schrijft `a.Checklist` en zet de ids erin).
- **Opslag**: `NieuwPuntAsync(act, punt, naPuntId)` (null = onderaan, 0 = bovenaan), `ZetPuntTekstAsync`,
  `ZetPuntKlaarAsync` (bewaart wie en wanneer), `ZetPuntVolgordeAsync`, `VerwijderPuntAsync`, `ActiviteitVanPuntAsync`;
  elke wijziging zet de activiteit op gewijzigd. Ook in de geheugen-variant.
- **Scherm** (pop-up, onder Samenvatting): per groepje de punten met greep, vinkje, tekstvak en kruisje, en een vak
  "+ punt (Enter)" dat de cursor houdt (`_puntVersie` maakt het leeg opnieuw, `_focusNa`); knop + Kopje; tekst
  leegmaken = weg; verplaatsen met slepen aan de greep (losgelaten op een regel = ervoor, op "+ punt" = onderaan dat
  groepje) of Alt+pijl. Bij een nieuwe activiteit zonder titel eerst de titel. Kaartje: chip `☑ 3/10`, groen als alles
  af is. Een wijziging van een collega of via de API werkt de open pop-up bij.
- **API**: `checklist` bij aanmaken (groepen `{kop, punten}`, losse punten of teksten; alles of niets blijft gelden),
  in `GET /activiteiten/{id}` met ids, `voortgang` overal; `POST /activiteiten/{id}/checklist`, `PATCH` en `DELETE`
  `/checklist/{puntId}`. `checklist` in een PATCH van de activiteit geeft een fout met de juiste adressen. De volgorde
  kan niet via de API. Dit is de eerste `DELETE` in de API.
- Getest lokaal (board in het geheugen, proefsleutel): de API met `ablijst-test.sh` in de scratchpad (aanmaken met
  lijst, toevoegen onder een bestaand en een nieuw kopje, afvinken, vijf foutgevallen, kopje weg), en het scherm met
  echte klikken (afvinken, twee punten achter elkaar typen, + Kopje) en nagebootste sleepgebeurtenissen (verslepen,
  naar het eind van een groepje, Alt+pijl, kruisje); een PATCH via de API verscheen meteen in de open pop-up.
  **Niet getest:** de echte tabel, slepen met de muis (het sleepgereedschap van de testbrowser gaf geen sleepgebeurtenis),
  twee schermen tegelijk.

## Offertedocument, stap 1 (20-11-2026)

Wens gebruiker: "een offerte maken op basis van een calculatie; stip aan de horizon een Word-achtig document waar je
(delen van) de calculatie als blok in sleept en dat gekoppeld blijft". Afgesproken opzet in drie stappen; **gebouwd zijn
stap 1, 2 en 3**: per offerte één document uit blokken, gemaakt uit een vaste opzet. Stap 2 = meer blokken (eigen tabel, twee
naast elkaar), stap 3 = slepen uit de boom en sjablonen per BV. Voorgesteld en niet tegengesproken: gekoppeld tot
versturen en daarna vast; het document staat **naast** de offerteregels (die blijven bestaan).
- Script **`OfferteDocumenten_MariaDB.sql`** (zelf draaien): `OfferteDocumenten` (OfferteID uniek, Status 0 concept /
  1 vastgelegd, Versie, Data = de blokken als JSON, Vast = de opmaak bij vastleggen). Zonder script: uitleg in het scherm.
  Lokaal `OfferteDocumenten__Geheugen=true`.
- **Blokken** (`Services/OfferteDocument.cs`, `OfferteDocumentData.Schoon` laat alleen dit door): `tekst` (html met
  alleen b/i/u/br/p/div/ul/ol/li, `SchoonHtml`), `kop`, `prijs` (groep = id van een groep in de boom of leeg = hele
  calculatie, diepte 0-9, regels geen/omschrijving/prijs, aantallen, uren), `plaatje` (data-URI, breedte %,
  onderschrift), `voorwaarden`, `ondertekening`, `pagina`. Velden in tekst en kop: `{klant}`, `{contactpersoon}`,
  `{offertenummer}`, `{omschrijving}`, `{project}`, `{datum}`, `{totaal}`.
- **Gekoppeld** = een prijstabel bewaart alleen de verwijzing; `OfferteDocumentService.WeergaveAsync` rekent de boom
  elke keer opnieuw uit (`Prijsboom.Bouw`, zelfde rekenregels als `CalculatieData.Totalen` en bereken() in de boom).
  **Kostprijs, overhead en marge zitten niet in `Prijsboom`**, dus een blok kan ze niet tonen. Wat een tabel niet toont
  maar wel meetelt wordt een regel "Overig"; een centverschil door afronden gaat naar de grootste regel (`RondAf`); een
  groep zonder bedrag komt er niet op. Een verwijzing naar een groep die niet meer bestaat geeft een rode melding in het
  blok en houdt vastleggen tegen.
- **Eén plek bepaalt de opmaak**: de server maakt per blok de HTML, met de stijl van de offerte-PDF
  (`OffertePdfService.Stijl`, `Briefhoofd`, `Voorwaarden`, `Ondertekening` zijn daarvoor uit `Html` gehaald en internal)
  plus `DocStijl`. Het bewerkscherm `wwwroot/offertedocument.html` (iframe op
  `Components/Pages/OfferteDocumentPagina.razor`, `/projecten/offertedocument/{id}`) laadt die stijl en tekent tekst, kop
  en plaatje zelf; alles van het scherm heet `ed-…` omdat de PDF-stijl klassen als `kop`, `klein`, `r` heeft. Bij een
  keuze in een prijstabel en als het venster weer focus krijgt: `POST …/weergave` (bewaart niets).
- **Adressen** `/offertedocument/api/{offerte}` (`Services/OfferteDocumentApi.cs`): GET, POST `maak`, PUT (versie; 409
  bij verouderd of vastgelegd), POST `weergave`, `vastleggen`, `vrijgeven`, `wis` (alleen concept), GET `pdf`
  (`?download=1`). Wijzigen: gekoppelde werknemer of Directie, ook weer bewerkbaar maken.
- **Vastleggen** bewaart in `Vast` de stijl, het briefhoofd, de HTML per blok, de hele pagina en het totaal; de PDF en
  het scherm komen daarna daaruit. Staat de calculatie later op een ander totaal, dan zegt het scherm dat.
- **Versturen**: `OfferteVersturenVenster` gebruikt het document als de offerte er een heeft
  (`HtmlVoorPdfAsync`; anders de gewone PDF) en legt het vast bij "Verstuurd". Het offertebedrag in de lijsten komt nog
  uit de offerteregels, niet uit de calculatie: **open punt**.
- **Stap 2 (zelfde dag, "graag door met stap 2")**: blok `tabel` (rijen = lijst van lijsten platte tekst, hooguit 8
  kolommen en 100 rijen, `kop` = eerste rij is kopregel, `rechts` = kolommen rechts uitgelijnd; velden als `{totaal}`
  werken in een cel) en het veld `deel` op elk blok behalve `pagina` (half / derde / tweederde): opeenvolgende blokken
  die samen op een regel passen staan naast elkaar (`doc-rij`; de server en `teken()` in het scherm groeperen op
  dezelfde manier, som tot 1). In het scherm: knoppen + rij / + kolom / − rij / − kolom / kop / rechts in de strip
  (ze werken op de cel van de cursor), Enter = cel eronder (in de laatste rij een rij erbij), cellen plakken uit Excel
  vult vanaf de cursor en laat de tabel groeien. Tussen twee blokken naast elkaar staat geen +; zet er eerst een op
  hele breedte. **Valkuil:** `JsonArray.Add(string)` is de generieke `Add<T>` en maakt een waarde die opties zonder
  `TypeInfoResolver` niet kunnen schrijven (500 bij opslaan); de opties hebben nu een resolver en de cel gaat via
  `JsonValue.Create`. Getest: tabel maken, plakken uit Excel, rij en kolom erbij en eraf, kolom rechts, plaatje 1/3
  naast tekst 2/3, opslaan, en de PDF (tabel en naast elkaar kloppen, `{totaal}` in een cel ingevuld). Niet getest:
  drie blokken naast elkaar, een prijstabel in een smalle kolom, de knoppen met een echte muisklik.
- **Stap 3 (zelfde dag, "Go stap 3")**: (a) **paneel Calculatie** links van het vel (`tekenBoom`, knop 🧮 Calculatie,
  open/dicht in localStorage `mde-offdoc-boom`, de eerste keer open vanaf 1100 px): de groepen van de boom met hun
  verkoop; een item slepen naar het vel = een `prijs`-blok van die groep voor of na het blok waar je loslaat
  (`sleepGroep`, `prijsVan`: een groep zonder groepen eronder krijgt regels = omschrijving), dubbelklik = onderaan maar
  boven de ondertekening. `POST …/weergave` geeft nu ook `groepen` terug, zodat paneel en keuzelijst meegaan met de
  calculatie. Slepen vanuit de calculatiepagina zelf (een ander venster) is het niet. (b) **Sjablonen**
  (`OfferteSjablonen_MariaDB.sql`, zelf draaien; zonder tabel geen knop en geen keuze): `OfferteSjablonen` met Naam,
  BvID (NULL = alle BV's) en Data. `POST /{offerte}/sjabloon` {naam, alleBvs, vervang} bewaart het document van die
  offerte (`AlsSjabloon` haalt `groep` uit de prijstabellen: een groepnummer geldt alleen in zijn eigen calculatie);
  bestaat de naam al voor dezelfde BV dan 409 met `bestaat` en vraagt het scherm of hij vervangen mag worden.
  `POST /{offerte}/maak?sjabloon=id` begint ermee (gaat weer door `Schoon`); GET zonder document geeft `sjablonen`
  voor de BV van het project plus die voor alle BV's; `POST /sjablonen/{id}/wis`. Bewaren en wissen: wie het document
  mag wijzigen. Getest: paneel, slepen van een deel en van de hele calculatie (via nagebootste sleepgebeurtenissen),
  sjabloon bewaren, 409 bij dezelfde naam, kiezen bij een nieuw document (prijstabellen zonder groep), wissen. Niet
  getest: slepen met de echte muis, een offerte van een andere BV (beide proefoffertes zijn AUTO), de echte tabel.
- **Offertebedrag uit de calculatie (zelfde dag, "pak het offertebedrag uit de calculatie maar op")**: heeft een
  offerte een document, dan is het offertebedrag `Calculaties.Verkoop`, en bij een vastgelegd document
  `OfferteDocumenten.VastTotaal` (nieuwe kolom; het script heeft er een `ALTER … ADD COLUMN IF NOT EXISTS` bij, dus
  **nog een keer draaien**). Zonder document of zonder calculatie: de som van de regels.
  `MySqlOfferteRepository.DocumentBedragAsync` geeft de subquery of "NULL" naar wat er bestaat (tabellen en kolom,
  hooguit eens per minuut gekeken tot alles er is); `RegelSelect(…)` (lijsten, project) en `GetAsync` gebruiken hem.
  `OfferteTotalen`: `Regels` (som van de regels), `Document` (null = geen document) en `Totaal = Document ?? Regels`;
  de gewone offerte-PDF en de voorwaarden zonder calculatie gebruiken `Regels`. Bij de offerte staat dan "Som van de
  regels (telt niet mee)" en het totaal uit het document. `ZetStatusAsync` van het document kreeg `vastTotaal`.
  Getest: de productiedatabase had de tabel al (document bij 999, zonder de kolom): de offerte toont € 18.866,73 uit
  het document; de vorm van de query met kolom nagelopen met een nagebootste tabel. Niet getest: een vastgelegd
  document met de kolom.
- **Voorpagina (punt van Edwin, 23-11-2026: "ook voorpagina als sjabloon, een pagina met een afbeelding, een naam")**:
  het briefhoofd is een blok geworden (`briefhoofd`, hooguit één, niet te verwijderen, wel te verplaatsen), zodat er
  blokken vóór kunnen. Een document van vóór die tijd heeft het blok niet: `OfferteDocumentData.MetBriefhoofd` zet het
  dan vooraan (bij tonen, opmaken en opslaan), dus oude documenten zien er hetzelfde uit; een oude vastgelegde opmaak
  heeft het briefhoofd nog los (`W.kop`), het scherm valt daarop terug. Nieuwe blokken: `titel` (26 pt, gecentreerd),
  `ruimte` (hoogte in mm) en `uitlijnen` (midden/rechts) op een tekstblok. Begint het document met iets anders dan het
  briefhoofd, dan krijgt de eerste pagina van de PDF geen voetregel (`@page :first`). In het +-menu helemaal bovenaan
  staat 📄 Voorpagina (opzet) zolang het document met het briefhoofd begint: witruimte, titel `{omschrijving}`,
  gecentreerd `{klant}` en nummer met datum, nieuwe pagina. Een sjabloon neemt de voorpagina mee (het is gewoon het
  begin van het document). Getest lokaal (geheugen): opzet invoegen, plaatje erbij, opslaan, PDF (voorpagina zonder
  voetregel, velden ingevuld, daarna de offerte), bewaren als sjabloon en er een nieuw document mee beginnen. Niet
  getest: een bestaand document uit de database (zonder het blok) bewerken en opslaan.
- **Leesbare gekozen regel in de offertelijst** (melding Edwin, zelfde dag): `.of-lijst .wn-naam.actief small` is wit
  (was grijs op het blauw) en het statusplaatje staat daar op wit.
- **Opmaakmodus met één knop** (wens gebruiker, zelfde dag: "onrustig als je eroverheen gaat met de muis"): niets in
  het bewerkscherm reageert meer op wijzen. Knop 🧩 Opmaak (`opmaak`, localStorage `mde-offdoc-opmaak`, standaard uit)
  zet klasse `ed-opmaak` op het vel: dan hebben alle blokken een rand en staat de + ertussen; de strip met knoppen en
  de instellingen horen bij het **gekozen** blok (`gekozen`, klasse `ed-gekozen`; gezet bij klikken of typen in een
  blok, `kies()`), niet bij de muis. Uit de opmaakmodus is er alleen het document: typen, Ctrl+B/I/U, Enter in een
  tabel, plakken en slepen uit het calculatiepaneel werken, maar blokken toevoegen, verplaatsen, breedte en
  instellingen niet. Bekeken in de browser: zonder de modus niets zichtbaar bij wijzen, met de modus randen, + en de
  knoppen van het aangeklikte blok.
- **Alleen het vel schuift** (wens gebruiker, zelfde dag): in `offertedocument.html` is `body` een kolom zonder eigen
  schuifbalk; de balk en de meldingen staan vast, het paneel ook, en `.ed-schuif` om het vel schuift (`teken()` bewaart
  diens scrollTop). De pagina heeft `page vulhoogte` (app.css, vanaf 900 px): het kader neemt de rest van de hoogte,
  zodat `main.inhoud` niet schuift. **Plaatje plakken** luistert nu op het hele document (niet alleen in een blok);
  zonder blok komt het bij `onderaan()` (boven een afsluitende ondertekening), net als dubbelklik in het paneel.
- Getest lokaal (documenten in het geheugen, offerte 999 met de echte calculatie, rechten tijdelijk open en
  teruggezet): maken, totaal gelijk aan de calculatie (€ 18.866,73), niveaus/regels/uren kiezen, tekst met vet en een
  veld, een `<script>` komt als tekst terug, kop toevoegen, plaatje slepen, blok verplaatsen, PDF (2 pagina's, velden
  ingevuld), vastleggen (alleen lezen, PUT geeft 409), vrijgeven, verdwenen groep. **Niet getest:** de echte tabel, het
  verstuurvenster met een document, de melding na een gewijzigde calculatie, twee gebruikers tegelijk, slepen met de
  greep met de muis, plakken uit Word, een Engelse offerte.

## Calculaties, stap 1 (10-11-2026)

Het voorbeeld "Calculatieboom FIT Clean" (claude.ai-artifact, goed ontvangen door collega's) in de app. Besluiten gebruiker:
**per offerte één calculatie**, **de bestaande boom overnemen** (zelfde bediening), eerste stap = **calculeren en
bevriezen**; werkorders aanmaken (budget, kostenbegroting, delen met begrote uren) en boeken op delen volgen later.
- Script **`Calculaties_MariaDB.sql`** (zelf draaien): `Calculaties` (OfferteID uniek, Status 0 concept / 1 bevroren,
  Versie, Data = de boom als JSON, totalen voor de lijst) en `CalculatieTarieven` (kostprijs per uur per UrenActiviteit,
  beginwaarden blad Uurtarief). Zonder script: uitleg op de pagina.
- **Boom** = `wwwroot/calculatieboom.html`: gemaakt uit het artifact met scratchpad `calcboom.py`; **wijzig voortaan dit
  bestand**. Draait in een iframe (eigen opmaak, botst niet met app.css); thema volgt `html[data-thema]` van de app.
  Laadt/bewaart via **`/calculaties/api/{offerte}`** (Program.cs): GET (info, activiteiten met tarief, data, versie,
  rechten), PUT (debounce 0,7 s, met versie: verouderd = 409 en stoppen; bevroren mag alleen wat
  `CalculatieData.Kern` weglaat veranderen: notities, in-/uitklappen), POST `bevries` / `ontdooi`. `RO()` in de boom =
  bevroren of geen recht. Werkordernummers in de vooruitblik = projectnummer-01…; knop Werkorders aanmaken staat uit.
- **Rechten**: lezen = aangemeld; wijzigen/bevriezen = gekoppelde werknemer (zoals offertes) of Directie; ontdooien =
  Directie; tarieven = Financial/Directie. Bron bij een notitie: alleen de bestandsnaam (filestore later).
- **Pagina** `Components/Pages/Calculaties.razor` (`/projecten/calculaties`, `/{offerteId}`): recente calculaties of
  offertes zoeken (`IOfferteRepository.ZoekAsync` + `VoorOffertesAsync`), maken (leeg of kopie van een andere in het
  project), tarieven. **Overzicht** (wens gebruiker): standaard een **boom Klant ▸ Project ▸ Offerte** (de laatste 500
  offertes of de zoekresultaten, met hun calculatie), op klant- en projectregel chipjes per offertestatus, aantal
  calculaties/bevroren, offertebedrag, uren en verkoop van de calculaties; filterknoppen offertestatus (meer tegelijk) en
  calculatie (nog geen / concept / bevroren) met aantallen; klanten dicht tenzij je zoekt of filtert; weergave Lijst =
  dezelfde regels plat. Menu Projecten: groep **Offertes en calculaties**, tegel Calculaties; knop 🧮 Calculatie bij een
  offerte. Repository `Services/ICalculatieRepository.cs`; lokaal `Calculaties__Geheugen=true` (offertes echt,
  calculaties en tarieven in het geheugen, ook zonder script).
- Getest met Geheugen en rechten tijdelijk open (teruggezet): maken, plakken uit Excel (5 regels, verkoop € 335.664 =
  nagerekend), opslaan met versie, 409 bij een oude versie, 423 bij een getal na bevriezen, notitie na bevriezen wel,
  ontdooien, werkordernummers 224112-01/-02, donker thema. Niet getest: echte database, twee echte gebruikers tegelijk.

## Ingelogde gebruiker in losse adressen (10-11-2026)

Melding gebruiker: de calculatieboom stond in productie op "Concept · alleen lezen". Oorzaak: `HuidigeGebruiker` leest de
gebruiker via Blazor's `AuthenticationStateProvider`, en die is bij een gewoon HTTP-verzoek (minimal API) niet gezet →
iedereen "niet ingelogd" (`GetAuthenticationStateAsync` gooit, `LaadAsync` vangt). Nu zet een middleware in Program.cs
(na `UseAuthorization`) per verzoek `IHostEnvironmentAuthenticationStateProvider.SetAuthenticationState(ctx.User)`.
Gevolg ook elders: **/bestand en /voorbeeld** van vertrouwelijke soorten (personeelsdossier, BV-documenten,
verzekeringen, berichtbijlagen) en de **Fusion-download** controleerden tot nu toe tegen een niet-ingelogde gebruiker
(soorten: altijd geweigerd; Fusion: `!Gekoppeld` liet iedereen door); nu tellen de echte rechten. `MagRabobank` las al
zelf het cookie. Lokaal alleen niet-ingelogd getest (pagina's en API laden, geen fouten in het logboek).

## Banktransacties: rustiger detail, ongekoppeld nalopen, betalingscheck op rekening (11-11-2026)

Wensen gebruiker. **Detailvenster**: velden onder elkaar en links (`.voorbeeld-inhoud.bankdetail-inhoud` = display block; de
voorbeeldvenster-stijl stond later in app.css en centreerde alles, vandaar het lege stuk bovenin). **Factuur koppelen** in hetzelfde
venster (een tweede venster werkte niet handig): open zolang het bedrag niet gedekt is, anders achter een knop (`_koppelOpen`). Kolom Tenaamstelling
heet **Tegenpartij** en toont `NaamTegenpartij` (anders de tenaamstelling; die was altijd leeg).
**🔗 Ongekoppeld…** (Financial/Directie): de transacties in de lijst zonder factuur (max. 300) nalopen met`FactuurKandidatenAsync`;
`Beste`: zeker = één met nummer, bedrag en rekening (of nummer en bedrag als geen voorstel de rekening kent), aangevinkt;
anders één met rekening en bedrag, nog nergens gekoppeld ("zelf bekijken"). Een factuur maar bij één transactie. Per regel
koppelen of de aangevinkte samen (met bevestiging). Lezend gemeten sep-okt 2026: 354 ongekoppeld, 60 zeker, 10 zelf bekijken,
21 s. **Betalingscheck**: `OpenFactuur.KlantId`, `Ontvangst.Tegenrekening`, `KlantRekeningenAsync` (Relations.IBAN +
RelatieIbans); stap 4 van `Betalingsmatcher`: bedrag gelijk en de betaler is een bekende rekening van de klant = aangevinkt,
ook als een andere klant een factuur met hetzelfde bedrag open heeft (gemeten: 4 voorstellen kregen dit). Detailvenster en
scan niet in de browser gezien (lokaal geen bankrekeningen zonder login); de logica lezend getest via de dll.

**Datum in de beoordeling** (11-11-2026): `FactuurKandidaat.Dagen` (transactie min factuur); `DatumPast` = -7..120 dagen,
`NaBetaling` (> 7 dagen na de betaling: nooit zeker), `Oud` (> 120). Volgorde nummer > rekening > bedrag > datum > niet elders;
de scan kiest bij rekening + bedrag de laatste factuur vóór de betaling (maandelijkse facturen). Lezend sep-okt: 291 ongekoppeld
(de gebruiker had er al ruim 60 gekoppeld), 7 zeker, 7 zelf bekijken.

## Artikelen: 🛒 In orderbatch (11-11-2026)

Verzoek collega Stein (zat ook in Access): knop naast ✎ Bewerken in het artikeldetail, voor iedereen (zoals de scanner).
`Components/OrderBatchVenster.razor`: aantal (−/＋ per verpakking van de voorkeursleverancier; afronden doet
`IOrderBatchRepository.VoegToeAsync` al, het venster toont "wordt N"), werkorder (voorraadorders; sinds 25-11-2026, verzoek Stein, vooraf de **laatst
gebruikte van dit account** en anders leeg, was de standaard-voorraadorder: `ZetLaatsteWerkorder` leest
`mdeOpslag` met sleutel `mde-batch-werkorder-<werknemer>`, dus per account per toestel, geschreven na een geslaagde
toevoeging; een gesloten of verdwenen werkorder = leeg; 🔍 = `WerkorderKiezer` met AlleenInkoop), opmerking; Enter = toevoegen. Samenstelling = onderdelen
los in de batch. `viaScanner: false`, daarna `BatchBel.Meld()`. Lokaal alleen het venster bekeken (geen geheugenstand
voor de orderbatch, dus niet toegevoegd).

## Rechten: Artikelbeheer, bankrekeningen alleen Financial/Directie (11-11-2026)

- **Artikelen en Artikelsamenstellingen wijzigen**: recht `Artikelbeheer` (nieuwe kolom, `Werknemers_Artikelbeheer_MariaDB.sql`,
  vinkje in Werknemers ▸ Rechten) of Directie. Daarvoor keek de code naar `Inkoop` en `Beheer`: **die kolommen bestaan niet**
  in `Werknemers` (alleen Directie mocht dus), en wie niet aan een werknemer gekoppeld was (`!Ik.Gekoppeld`) mocht alles;
  dat gat is dicht. "+ Artikel" (nieuw artikel aanmaken) blijft voor iedereen. Nog open: `Mag("Beheer")` staat ook in
  MainLayout, Instellingen, Onderhoud en Werkplekken (daar telt dus alleen Directie of niet ingelogd/gekoppeld).
- **Relaties ▸ Bankrekeningen** (tab, zijblok Rekeningen en IBAN/BIC in Opties) alleen met Financial of Directie
  (`MagIbansBeheren`); anders worden de rekeningen ook niet geladen.
- **Financiën ▸ Bankrekeningen**: BV-keuze bovenaan ("Alle BV's", per BV met aantal, "zonder BV" achteraan), zoals bij
  Banktransacties; een nieuwe rekening krijgt de gekozen BV.
- **Banktransacties: rekening kiezen op id** (melding gebruiker): de keuzelijst gebruikte het rekeningnummer als waarde, en
  nieuwe rekeningen zonder nummer (IBAN First, creditcards, import volgt) gaven dus "" = alle rekeningen. Nu `_rekeningId`;
  zonder nummer = geen regels. In de lijst staat zo'n rekening als "Omschrijving · nog geen nummer".

## Bestellingen: lege regel staat klaar (23-11-2026)

Wens gebruiker, zoals bij uren. `Bestellingen.razor`: `KlaarRegel` is een `Orderregel` met Id 0 (aantal 1, stuks,
standaard leverdatum) die achter `_regels` wordt getekend maar er niet in zit (tellingen en totalen kloppen dus) en
**niet in de database staat**. `BewaarRegel` bewaart hem pas als artikelcode, omschrijving, MDE-nummer of prijs is
ingevuld (`KlaarLeeg`); daarna komt er een nieuwe. De bewaarde rij houdt zijn `@key` (`Sleutel`, `_sleutels`), anders
blijft de cursor in de nieuwe lege rij staan en typ je daar verder. `_regelSlot` zet het bewaren van regels na elkaar
(twee velden snel achter elkaar gaven anders twee regels). "+ Regel" zet alleen nog de cursor in de lege regel
(`mdeSnel.focus`); bijlage- en wisknop staan er niet op zolang de regel niet bewaard is.

## Bestellingen: getypte artikelcode opzoeken (23-11-2026)

Wens gebruiker. `Bestellingen.ZetArtikelcode` (onchange van de artikelcode): eerst bewaren zoals altijd, dan
`IArtikelRepository.ZoekOpCodeAsync(code, leverancier, 50)`: **precies** die code als `ArtikelCodeMDE`,
`ArtikelCodeFactory` of `ArtikelSupplier.ArtikelNummerSupplier` (standaard en maakdelen door elkaar; wat we bij de
leverancier van de order kopen bovenaan), en een getal ook als `ArtikelID` (het MDE-nummer; melding gebruiker dezelfde
dag: 34567 gaf niets, want de code van dat artikel is FN3258-42-33). Keerzijde: een kaal getal dat een bestelnummer van
de leverancier is en toevallig ook een MDE-nummer, zet dat MDE-artikel in de regel. Niets precies gevonden en minstens
3 tekens: nog een keer met `begin: true` (code begint zo: FN3258 vindt FN3258-42-33); dat geeft altijd de lijst, ook bij
een enkele treffer. 1 treffer = `VulArtikel` (het oude `ArtikelGekozen`: code, omschrijving,
MDE-nummer, prijs/korting van de leverancier, minimale hoeveelheid, bijlages), behalve als de regel al bij dat artikel
hoort. Meer = `ArtikelZoekVenster` opent met die lijst (`Voorstel`); Annuleren laat de getypte code staan. Geen = vrije
tekst. Alleen als de code echt veranderd is en minstens 2 tekens heeft. Let op: een treffer overschrijft omschrijving en
prijs die al in de regel stonden.

## Bestellingen: pakbon om mee te geven (11-11-2026)

Wens gebruiker: delen die iemand naar de leverancier rijdt (bv. naar Nederlandse Anodising) krijgen een pakbon mee. Knop
**📦 Pakbon** in de regelsbalk van Bestellingen: maakt in `Pakbonnen` een bon voor de leverancier (`Orders.Supplier`, net als
`Pakbonnen.RelationID` een `Relations.id_supplier`), t.a.v. het contact van de bestelling, met de regels van de bestelling
(zonder kostenregels, `PakbonRegels.IsKostenregel`, gedeeld met Pakbonnen ▸ Uit PO), gewicht uit Artikelen, Remark
"Uit PO-…" en referentie "PO-…". Daarna meteen de PDF (`PakbonPdfService`) in een venster: Met afbeeldingen, Downloaden,
✎ In Pakbonnen (`?pakbon=`). Is er al een pakbon met een regel "Uit PO-…" (`IPakbonRepository.PakbonnenVanPoAsync`), dan
eerst de vraag die te openen (Annuleren = nieuwe). Lokaal getest met `Pakbon__Geheugen=true` op PO-18521 (3 regels, 3,471 kg).

## Bestellingen: importeren uit een andere bestelling (11-11-2026)

Wens gebruiker (frezen bij Jansen, daarna anodiseren bij Nederlandse Anodising). Importeren ▸ **📦 Uit andere bestelling**
(`Components/ImportBestellingVenster.razor`): bestelling zoeken (`IBestelRepository.ZoekAsync`, de recentste bij openen), regels
aanvinken met eigen aantal; artikelcode, omschrijving, MDE-nummer, eenheid en werkorder gaan mee, leverdatum = die van de nieuwe
bestelling. Opties: prijzen niet overnemen (standaard), tekst vóór de omschrijving ("Anodiseren:"), "uit PO-…" in de
opmerking, en **bijlagen per soort** (PDF/STEP/DXF met aantallen, wens gebruiker; nieuwste per bestandsnaam, gekopieerd
via `FilestoreService`). Lokaal bekeken met PO-18506 (Jansen, 4 regels, elk DXF/PDF/STEP); niet toegevoegd.
Zoeken (wens gebruiker): `IBestelRepository.ZoekVoorImportAsync` - elk woord past op PO-nummer, leverancier, omschrijving of
besteller (`Orders.Created by`, NaamVoluit/Afkorting): "Jansen Leon" = bij Jansen door Leon Kerkvliet; kolom Besteller in de lijst.
Bouwwaarschuwingen opgeruimd (11-11-2026): 0 warnings.

## Grootboekrekeningen en grootboek per afschrift (11-11-2026)

Wens gebruiker. Script **`Grootboekrekeningen_MariaDB.sql`**: tabel `Grootboekrekeningen` (BvID, Administratie = naam uit de
export, Code als tekst met voorloopnul, Naam, CodeRelatieKostenplaats, Actief; uniek per administratie + code; nooit wissen,
niet-actief) en `banktransacties.GrootboekID`. `Services/IGrootboekRepository.cs`: `GrootboekExcel.Lees` (OpenXml; kopregel op
naam, cellen zonder verwijzing, code als getal -> voorloopnul terug tot de gebruikelijke lengte), `Vergelijk` (nieuw /
gewijzigd / gelijk / ontbrekend), MySql (BvID op naam of afkorting van de eigen BV, zonder punten en spaties), Geheugen
(`Grootboek__Geheugen=true`), `GrootboekKoppeling` (tabel/kolom aanwezig). Financiën ▸ Bank ▸ **Grootboekrekeningen**
(`/financien/grootboekrekeningen`, Financial; beheren Financial/Directie): filter administratie, zoeken, naam en kostenplaats
bewerken, actief, toevoegen, **Excel inlezen** met voorbeeld (ontbrekende eventueel op niet-actief) en **Naar Excel** (zelfde
kolommen). Banktransacties: kolom Grootboek en in het detail een keuzelijst (de actieve rekeningen van de BV van die
bankrekening). Getest: inlezen van proefbestanden (tekst- en getalcodes) en de pagina met Geheugen; de koppeling in
Banktransacties niet in de browser (lokaal geen rekeningen zonder login).
**Ook .xls** (melding gebruiker: de export is een .xls): `GrootboekExcel.Lees` herkent de soort aan de inhoud: ZIP = xlsx
(OpenXml), OLE2 = Excel 97-2003 via het pakket **ExcelDataReader 3.7.0** (CodePages-encoding geregistreerd), HTML-tabel en
Excel 2003 XML (exports die zich .xls noemen), anders CSV/TSV (scheidingsteken uit de eerste regel). Cellen worden `Cel(Tekst,
Getal)`, daarna dezelfde `Verwerk`. Getest met proefbestanden in alle soorten (de .xls gemaakt met Excel).

## Factuur-inbox: foto's in de mail, opnieuw proberen, zonder factuur (11-11-2026)

Melding gebruiker: veel "Geen factuur gevonden" en "Bedrock gaf 503". Oorzaken: `MailService` sloeg elk onderdeel met
Content-Disposition **inline** over (bedoeld voor logo's), maar een op de telefoon geplakte foto en bijlagen uit Apple Mail
komen zo binnen; herkenning ging alleen op extensie; een 503 werd opgeslagen en de mail gelabeld, dus nooit opnieuw.
Nu: `MailBericht.Ingebed` (inline-onderdelen, `MailBijlage.Soort`/`Inline`; het Mail-scherm ziet ze niet), de ophaler
neemt ingebedde PDF's en foto's vanaf 100 kB mee (`MinIngebedFoto`), herkent op MIME-type (`Soort`, naam krijgt de juiste
extensie), meldt HEIC (iPhone) duidelijk, en `LeesMetHerhalingAsync` probeert bij 503/429/time-out na 5, 30 en 120 s opnieuw.
Te beoordelen: per regel **Opnieuw uitlezen** (`OpnieuwUitlezenAsync`, bewaarde bijlage, `BijwerkenGelezenAsync`) en **Mail
opnieuw verwerken** (`OpnieuwVerwerkenAsync`: nieuwe regels, oude genegeerd; anders "nog steeds geen factuur" met de
onderdelen van de mail); vinkje **Zonder factuur verbergen** en **Alle zonder factuur negeren**. Lokaal bekeken: 69 regels,
9 opnieuw uitlezen, 18 opnieuw verwerken. Niet getest: het ophalen zelf (de sleutel van het serviceaccount staat alleen
op de server). Transactielijst: rijen compacter, opmerking zonder kader (alleen `tr.bt-rij`; `.banktabel` zit ook in
het rechtenpaneel).

## Inkoopfactuur: Doorbelasten is 1 = 100% (11-11-2026)

`FacturenInkomend.PercentageDoorbelasten` is een geheel getal (standaard 100) dat Access als percentage toonde: alle 23.824
facturen staan op 1, 225 oude op leeg; views geven het alleen door, nergens wordt ermee gerekend. Het factuurvenster toonde "1 %".
Nu: lezen 1 -> 100% (leeg -> 100%), keuzelijst 100% / 0%, opslaan 1 of 0 (een nieuwe factuur schreef eerder 100 = 10.000% in Access).
Banktransacties-voorstellen zonder zoektekst: alleen bedrag telt alleen als de datum past en de factuur nog nergens hangt
(TME-factuur van 820 dagen, al gekoppeld, werd voorgesteld). Detailvenster: rijen dichter, opmerking zonder kader.

## Relaties: verwijzingen als keuzelijst, activiteiten (11-11-2026)

Wens gebruiker (Inkoop contactpersoon stond als 6299). `RelatieVelden`: `Lijst` = "Contactpersoon" (OfferteContactID,
OrderContact-id, DefaultVerzendContact; de contactpersonen van de relatie), "Taal" (OrderLanguage; `IBestelRepository.GetTalenAsync`,
0 = Nederlands), "Werknemer" (Responsible; in dienst, oud-werknemers als "(niet meer in dienst)"), "Relatie"
(DefaultVerzendAdres; alle relaties, in blokken van 200 want `ZoekAsync` geeft er hoogstens 200). Een waarde buiten de lijst
blijft zichtbaar als "#nummer". De lijsten laden bij het eerste openen van Inkoop of Kenmerken (`KiesVeldTab`).
**Activiteiten**: `Business_id` stond overal op 0; op die plek nu vinkjes uit `RelationActivities` (29 soorten) via
`ActivityPerRelation` (24 relaties hadden er al; `GetActiviteitenAsync`, `ZetRelatieActiviteitAsync`). Bankrekeningen: geen
voorbeeldteksten in de invoervakjes (wens gebruiker). Lokaal bekeken (Moerland Engineering, Kalkhuis), niets gewijzigd.

## Relaties: bankrekeningen als lijst (11-11-2026)

Wens gebruiker: IBAN en BIC als bewerkbare lijst in plaats van twee velden. Script **`RelatieRekeningen_MariaDB.sql`** (na
RelatieIbans_MariaDB.sql): `RelatieIbans` + BIC, Omschrijving, Standaard, GewijzigdOp/Door, en de huidige IBAN/BIC van elke
relatie als standaard erin (11-11: 558 met IBAN, 554 met BIC). **De standaard blijft ook in `Relations.IBAN`/`BIC` staan**
(`ZetRelatieRekeningAsync`, alleen als er een standaard is): SEPA-betalingen (`IBetalingRepository`), factuur inlezen
(`GetBankgegevensAsync`, fraudecontrole in `FactuurVenster.ControleerIban`), Access en de BV-rekeningen lezen die kolommen.
Relaties ▸ tabblad **Bankrekeningen** (pas na het script; dan verdwijnen IBAN/BIC uit Opties en het zijblok): standaard
(rondje, met bevestiging), IBAN/BIC/omschrijving bewerken (IBAN met controlegetal, `Bankgegevens.IbanGeldig`; BIC leeg = uit
een NL-IBAN), ✕ (de standaard alleen als het de enige is), + Toevoegen. Alleen Financial/Directie wijzigt (fraudegevoelig).
Staat bij de relatie een IBAN dat niet de standaard in de lijst is (Access, "Uit screenshot"), dan een melding met
"Overnemen als standaard" (`RelatieIbans.SyncVanRelatieAsync`). Factuur inlezen dat een lege IBAN vult, zet hem ook in de lijst.
**Niet getest**: het tabblad en de schrijfacties (verschijnen pas na het script; lokaal niet tegen productie geschreven).

## Bekende rekeningen van relaties (11-11-2026)

Wens gebruiker: bij een koppeling transactie-factuur de tegenrekening bij de relatie onthouden (meer IBANs per relatie).
Script **`RelatieIbans_MariaDB.sql`**: tabel `RelatieIbans` (RelatieID, IBAN zonder spaties/hoofdletters, Bron, wanneer, door;
uniek per relatie+IBAN) en vullen uit de bestaande koppelingen (11-11: 155 rekeningen bij 135 relaties; 513 combinaties
waren al `Relations.IBAN`). `Services/RelatieIbans.cs`: `LeerAsync` (tegenrekening bij de leverancier/klant van de factuur,
alleen een geldig IBAN, niet als het al Relations.IBAN is), `LeerAllesAsync` (na het vastleggen, fout stopt niets),
`KentRekening` (SQL voor de matching). Geleerd bij: handmatig koppelen (Banktransacties, `KoppelFactuurAsync` met `door`),
de betalingscheck met deelbetalingen (`FactuurBetalingRepository.VerwerkAsync`) en Verkoopfacturen ▸ betalingen verwerken
(`VerwerkBetalingenAsync`). Gebruikt in de voorstellen ("zelfde rekening") en achter de tegenrekening in het detail.
Relaties ▸ zijblok **Rekeningen** (altijd: eerst Relations.IBAN, dan de bekende; ✕ bij een bekende voor Financial/Directie, bijvoorbeeld een betaaldienst:
sommige rekeningen horen bij meerdere relaties, zoals DEUT-rekeningen van webshops). Zonder de tabel doet alles niets.
De automatische betalingscheck (`Betalingsmatcher`) kijkt nog niet naar de rekening, alleen naar de naam.

## Banktransacties: factuur handmatig koppelen (11-11-2026)

Wens gebruiker (Weyers 26-10: "Rechnung 2026185", geen koppeling). Detailvenster ▸ **Factuur koppelen** (Financial/Directie):
soort uitgaand/inkomend (standaard op het teken van het bedrag), voorstellen zonder zoektekst, of zoeken (elk woord in
nummer, relatie, omschrijving of als bedrag, `AlsBedrag`). `IBankRepository.FactuurKandidatenAsync` (`Kant` = kolommen per
kant): **alleen facturen van de BV van de rekening** (`Invoices.Werkmaatschappij` / `FacturenInkomend.Admin`, leeg = 5254;
factuurnummers zijn per BV, 2026011 bestaat bij vijf BV's), niet al aan deze transactie. Volgorde: nummer uit omschrijving of
betalingskenmerk (`NummersIn`) > tegenrekening = IBAN van de relatie (Moerland/Denissen Engineering sturen allebei 2026011 van
€ 15.125) > zelfde bedrag > nog nergens gekoppeld > dichtst bij de datum. `KoppelFactuurAsync` (INSERT met `Datum`, niet dubbel),
`OntkoppelFactuurAsync` (✕ bij een gekoppelde factuur; weigert als de koppeling bij een `FactuurBetalingen`-regel hoort).
Alleen de koppeling: de betaald-status verandert niet. Dekken de gekoppelde facturen het hele bedrag, dan geen voorstellen meer
(link "Toch nog een factuur koppelen"); kloppen nummer, bedrag en rekening (of nummer en bedrag als geen voorstel de rekening
kent), dan alleen die, met een link voor de gedeeltelijke (`Volledig`, `AlleenVolledig`). Detail toont de BV achter de
rekening en de relatie(s) achter de tegenrekening. Lezend getest (console tegen de dll) op Weyers, Record Industry, GP
Stainless en de managementfees: elk de goede factuur bovenaan. Ook de managementfees van eerdere maanden hingen nergens aan.
**Let op (11-11-2026):** commit 3f51963 zette per ongeluk de CLAUDE.md van InventorTools hier neer (script las een relatief
pad uit de verkeerde map); hersteld uit 983a741. Lees en schrijf CLAUDE.md altijd met het volledige pad.

## Todo-overzicht per werkzaamheid (10-11-2026)

Wens gebruiker. Vinkje **Per werkzaamheid** (standaard aan, onthouden via `mdeOpslag` `todoGroeperen`): per Wat een kop
(`tr.todo-groep`) met het aantal open (en gereed bij Ook gereed), klik = in-/uitklappen (`_dicht`), knoppen Alles open /
Alles dicht; de kolom Wat valt dan weg (`Kolommen`, kopklasse `todo-toel-kop` in plaats van `nth-child(5)`). Rij als
RenderFragment `Rij`. Lokaal bekeken met de echte punten (155 open, 13 werkzaamheden), niets afgevinkt.

## Banktransacties: eerst de BV, dan de rekening (10-11-2026)

Wens gebruiker. Keuzelijst **BV** vóór Rekening (alleen als je rekeningen van meer dan één BV mag zien); de rekeninglijst
toont dan alleen die BV, "Alle rekeningen van AUTO" telt alle rekeningen van die BV (`RekeningenVanBv`, `Gekozen()`).
`Bankrekening` heeft `Bv` (afkorting, anders naam, uit Relations via `Bankrekeningen.BVid`); een rekening zonder BV valt
onder "zonder BV" (nu geen). "Saldo alle rekeningen" blijft alle rekeningen waar je bij mag; het andere saldo heet nu
naar de keuze (rekening / BV / gekozen rekeningen). Lokaal niet in beeld te krijgen (zonder ingelogde werknemer geen
rekeningen); de query is lezend gecontroleerd: AUTO, HOLD, ME, PROD, ROB.

## Calculaties, stap 3: uren boeken op de delen van een werkorder (10-11-2026)

Wens gebruiker: per deel zien of het uitloopt. Zoals het ontwerp in de boom al zei: heeft een werkorder delen, dan is
het deel **verplicht**; de activiteit blijft zoals ze was (het deel zet hem niet).
- Script **`UrenDelen_MariaDB.sql`**: `Uren.WerkorderDeelID` (INT NULL, index). Daarna de app **herstarten**:
  `MySqlUrenRepository` leest de kolommen één keer; `KentWerkorderDeel` (nieuw op `IUrenRepository`, standaard false)
  zegt of de kolom er is, en zonder kolom staat alles uit (geen keuze, geen controle), zodat het scherm nooit een deel
  vraagt dat niet bewaard wordt.
- `Services/IWerkorderDelenRepository.cs`: `BeschikbaarAsync` (kolom + tabel WerkorderDelen), `DelenAsync` (actieve delen
  per werkorder), `StandAsync` (begroot tegen geboekt per deel, ook inactieve delen, plus "zonder deel" = uren op een
  werkorder met delen maar zonder deel; zonder `GeneratedByRule`-regels). Geen / MySql / Geheugen
  (`UrenDelen__Geheugen=true`: elke werkorder drie nepdelen met een nepstand).
- **Ureningave**: onder de werkorder een keuzelijst (`DeelKeuze`, oranje zolang leeg) als de werkorder delen heeft;
  één deel = vanzelf gekozen (`PasDeelAan`, ook bij een andere werkorder); bestaande regel slaat op bij het kiezen.
  `UrenService.ValideerAsync` eist het deel en controleert dat het bij de werkorder hoort; Plak kopieert het deel mee.
- **Calculatie, tabblad Werkorders** (na het aanmaken): delen als `geboekt / begroot u` (rood = meer dan begroot, gestippeld
  = zonder deel) en een kolom Geboekt; GET `/calculaties/api/{offerte}` geeft `stand` en `info.boekenOpDelen`. Het
  voorbeeldje "Uren boeken (volgt)" (`vulBoekDelen`) is weg; het tabblad heet geen "vooruitblik" meer.
- **Nacalculatie**, tab Uren (en Alles): per werkorder met delen een tabel Deel / Begroot / Geboekt / Verschil / %, altijd
  over alle jaren (het jaarfilter geldt daar niet).
- Lokaal getest met `UrenDelen__Geheugen` + `Calculaties__Geheugen`: keuze in een nieuwe regel (niet opgeslagen,
  Annuleren), nacalculatie van 224112 (rechten tijdelijk open, teruggezet), het tabblad Werkorders met nepgegevens in de
  browser (fetch vervangen). **Niet getest**: opslaan van een regel met deel en de SQL van `StandAsync` tegen de echte
  database (de kolom bestaat nog niet).

## Calculaties, stap 2: werkorders aanmaken bij klant akkoord (10-11-2026)

Besluiten gebruiker: groepen zonder werkorder (korting, afronding) **naar rato** over de werkorderbudgetten (de
keuze "apart" is uit de boom gehaald); **kostenbegroting** per werkorder (uren en materiaal); **delen nu al vastleggen**;
na het aanmaken **niet meer ontdooien** (ook Directie niet; wijzigen = meerwerk).
- Script **`CalculatieWerkorders_MariaDB.sql`** (na Calculaties_MariaDB.sql): `CalculatieWerkorders` (calculatie, groep-id
  uit de JSON, werkbon, budget, kosten, uren) en `WerkorderDelen` (werkbon, naam, begrote uren/kosten, activiteit;
  uniek per werkbon+naam; nog nergens zichtbaar, voor boeken op delen).
- Boom: tabblad Werkorders toont de volgende vrije nummers (`info.volgendWerkbon`) of na het aanmaken de echte
  (`WERKORDERS`, met link Project openen); knop **Werkorders aanmaken** (`maakWerkorders`: eerst alles opslaan, dan het
  plan uit `werkorderPlan()` naar POST `/calculaties/api/{offerte}/werkorders`).
- App controleert het plan (bevroren, versie, ouders vóór kinderen, namen, delen uniek, som budgetten = Calculaties.Verkoop
  ± € 1) en `MySqlCalculatieRepository.MaakWerkordersAsync` maakt in **één transactie** (calculatie en de werkorders van
  het project `FOR UPDATE`): Workorders (volgend Werkbonnummer, omschrijving = groepnaam, Open, Doorbelast deel 100,
  InkoopToegestaan, Budget, ParentWerkbonID), CalculatieWerkorders, WerkorderDelen, en ProjectKostenbegroting
  ("224112-05 Counter (calculatie Q224112-01)", soort uren/materiaal; alleen als die tabel bestaat). Ontdooien na het
  aanmaken = 423.
- Getest met Geheugen (rechten tijdelijk open, teruggezet): Counter + Buffer (sub) + Korting zonder werkorder →
  224112-07 en ↳ -08, budgetten 35.937 / 13.304 (nagerekend, samen de verkoop 49.241), tweede keer 409, ontdooien 423.
  **De SQL van MaakWerkordersAsync is niet tegen de echte database getest** (zou schrijven): eerste echte keer
  nakijken in Projecten (werkorders, Budget verdeling, Kostenbegroting).

## Banktransacties: gekoppelde facturen (10-11-2026)

Wens gebruiker: geen vergrootglas meer, maar **dubbelklik** op een regel voor de details; in de details de **gekoppelde
facturen** (`banktransacties_facturen_crossref`: `Factureninkomend-id` → FacturenInkomend, `Facturenuitgaand-id` →
Invoices; ~16.000 koppelingen, vooral inkomend) met een klik naar de factuur (`FactuurVenster` / `VerkoopFactuurVenster`,
na het detailvenster in de markup zodat ze erboven liggen). In de lijst een kolom **Facturen** (🔗 n, klik = details);
het aantal komt uit een afgeleide tabel die de koppeltabel één keer telt, niet per regel.
`IBankRepository.GekoppeldeFacturenAsync`, `Banktransactie.Facturen`. Lokaal alleen lezend getest (203 van 388 transacties
gekoppeld; factuur 597324 Drabbe BV geopend). Lokaal zie je geen transacties zonder ingelogde werknemer
(BankRekeningRechten).

## Voorraad per BV, stap 1 (10-11-2026)

MDE Automation en M-Pede Robotics (MPR) krijgen elk een eigen voorraad. Ontwerp (voorstel, stap 1 gebouwd): één
artikelbestand en één lokatieboom; de voorraad hoort bij de BV van de bovenste lokatie (type Bedrijf, 17) waar hij onder
ligt. Script **`VoorraadPerBv_MariaDB.sql`**: `Locations.BvID` (alleen op de bovenste lokatie); MDE (1) en Wees (10)
→ MDE Automation (5254); nieuwe bovenste lokatie "M-Pede Robotics" (MPR) voor de BV met afkorting MPR.
`LokatieBoom.Bv(id)` erft de BV van boven (`HeeftBvs` = script gedraaid). Artikelen > Voorraad/Bestellen: actuele
voorraad = som van de posities (zoals Artikelvoorraad) met per BV een regel (elke BV, ook 0; "niet ingedeeld" als er
voorraad zonder BV is). Voorraad > Artikelvoorraad: per BV in de totaalregel en een BV-label per plek.
**Lokaties beheren** (gebouwd 10-11-2026, Voorraad > Lokaties, `Components/Pages/Lokaties.razor`, vervangt Access
LocationTreeview/LocationToevoegen): boom van de vaste plekken (dragers optioneel, aantal artikelen hier en eronder),
zoeken/scannen `@L…`; details wijzigen (omschrijving, afkorting, type binnen Lokatiestructuur, "voorraad mag hier",
opmerking; systeemlokaties niet); BV kiezen op een bovenste lokatie van type Bedrijf; toevoegen onder de gekozen plek
(types volgens Lokatiestructuur, vinkje voor andere; dragers niet, die blijven bij Dragers), ook als reeks (aantal n:
"Vak 1..n", afkorting doorgenummerd na de hoogste Index van dat type onder de ouder); verplaatsen (`LokatieKiezer`);
wissen alleen zonder lokaties eronder, zonder voorraadmutaties en zonder inhoud; labels (Dymo, één of alles eronder).
Repository: `NieuweLokatieAsync`, `BewaarLokatieAsync`, `WisLokatieAsync`, `ZetBvAsync`. Lokaal: `Lokaties__Geheugen=true`
(leest echt, schrijft in het geheugen). Getest in het geheugen: gebouw/ruimte/3 stellingen onder MPR (label
MPR-S48-MAG-1), wissen, weigeren met plekken eronder. Niet getest: echt opslaan en printen.
**Voorraadstand per BV** (gebouwd 10-11-2026, Financiën > Voorraadstand): `StandOpDatumAsync` geeft nu een regel per
artikel, status **en lokatie** (`VoorraadstandRegel.LokatieId`); het scherm telt op per BV via `LokatieBoom.Bv`
(`BvId`/`Bv`, "niet ingedeeld" = geen BV erboven of geen lokatie). Kaarten per BV (klik = filter), filter BV, kolom BV
(bij Alle), Excel met kolom BV. Op de lokatieboom van nu, ook voor een datum in het verleden. Getoetst: totaal gelijk
aan de oude query (€ 481.778,10, 1075 regels op 10-11-2026); alles is nu AUTO, MPR leeg.
**Volgende stappen** (nog niet gebouwd): bij ontvangst boeken op een plek van de BV van de bestelling, inkopen voor de
eigen voorraad (zonder project), verplaatsen tussen BV's = interne verkoop.

## Factuurinbox: al ingevoerde facturen weghalen (10-11-2026)

Michiel voert inkomende facturen nog in Access in, dus die bleven in Inkomende facturen > Te beoordelen staan. Nu krijgt
elk stuk dat al bij Inkomende facturen staat het label "✓ al ingevoerd" en haalt de knop **Al ingevoerde weghalen (n)**
ze in één keer weg (FactuurInbox status 1 = verwerkt, met de gevonden factuur). Regels in `InboxDubbel`
(`Services/IFactuurRepository.cs`): zelfde factuurnummer (genormaliseerd: zonder spaties, punten, streepjes, schuine
strepen, `_`; hoofdletters gelijk) en hetzelfde totaal (5 cent) of een woord uit de leveranciersnaam (kort nummer < 4
tekens: beide). Mislukte het uitlezen (geen nummer), dan nummers uit onderwerp en bestandsnaam (min. 5 tekens, 4 cijfers),
en dan moet een woord uit afzender of onderwerp in de leveranciersnaam staan. Zoeken: `IFactuurRepository.ZoekOpNummersAsync`.
Lokaal tegen de echte inbox bekeken (155 van 225 herkend), niet weggehaald.

## Verzekeringen (9-11-2026)

Financiën > Organisatie > **Verzekeringen** (`Components/Pages/Verzekeringen.razor`, `Services/IVerzekeringRepository.cs`),
alleen Financial/Directie. Script **`Verzekeringen_MariaDB.sql`** (tabel `Verzekeringen`, FileStoreType 361
`Verzekeringspolis`). Per verzekering: BV (verzekeringnemer), soort, verzekeraar en tussenpersoon (relaties), polisnummer,
verzekerd bedrag, eigen risico, premie (of gekoppeld aan een vaste last: dan alleen lezen en al in Liquiditeit),
ingangs- en contractvervaldatum, stilzwijgend verlengd (termijn in maanden), opzegtermijn, status, beheerder, dekking.
- **Herinnering** (`Services/VerzekeringWaker.cs`, elke 6 uur): vanaf 30 dagen vóór de uiterste opzegdatum (volgende
  vervaldatum min opzegtermijn) een melding (soort `verzekering`, 🛡️, link `financien/verzekeringen?verzekering=`) aan
  de Directie en de beheerder; één keer per vervaldatum (`GemeldVoor`). In de lijst oranje/rood.
- **Overnemen uit Vaste lasten**: elke vaste last in een categorie met "verzeker" die nog niet gekoppeld is wordt een
  verzekering (soort geraden met `VerzekeringSoort.Raad`), gekoppeld aan die vaste last.
- **Documenten**: StoreType 361, afgeschermd zoals de BV-documenten (`FilestoreService.MagSoortZien`).
- **Eén bron** (besluit gebruiker 9-11-2026; script **`VerzekeringenBron_MariaDB.sql`**: `Verzekeringen.PremieDag/
  PremieMaand`, `VasteLasten.Einddatum`): de verzekering bevat premie, termijn en betaaldag; `Services/VerzekeringBron.cs`
  maakt/werkt bij elk opslaan de vaste last bij (categorie Verzekeringen, omschrijving max 45, BV, einddatum = dag vóór de
  vervaldatum bij opgezegd/beëindigd; geen premie = vaste last weg; wissen neemt hem mee). Na het script neemt het scherm
  bij het openen eenmalig de premie over van de al gekoppelde vaste lasten. In Vaste lasten 🛡️, Aanpassen opent de
  verzekering, geen ✕; Liquiditeit opent bij dubbelklik ook de verzekering. `VasteLast.Betaaldagen` stopt na `Einddatum`
  (`Volgende` is nu nullable). Lokaal ook `VasteLasten__Geheugen=true` (leest echt, schrijft in het geheugen).
- Lokaal: `Verzekeringen__Geheugen=true` (de waker draait dan ook; vul in tests geen beheerder in, die krijgt anders een
  echte melding).

## BV-structuur en meerdere BV's (9-11-2026)

Aanleiding: M-Pede Robotics wordt een aparte BV naast MDE Automation; uren en materialen worden over en weer gefactureerd.
Eerst de structuur (script **`BvStructuur_MariaDB.sql`, zelf draaien**): `Relations.Opgeheven` (datum) en tabel
`BvAandeelhouders` (BV, aandeelhouder, percentage, vanaf/tot). Gewenste structuur volgens de gebruiker: Moerland
Engineering en Denissen Engineering elk 50 % in MDE Vastgoed; MDE Vastgoed 90 % en F.M. Moerland Holding 10 % in MDE
Holding; MDE Holding in MDE Patenten; MDE Patenten in MDE Automation en M-Pede Robotics. MDE Robotics (5645) en MDE
Products (5646) vervallen. MDE Vastgoed, MDE Patenten en M-Pede Robotics bestonden op 9-11-2026 nog niet als relatie.
- **Vinkjes** (kolommen ongewijzigd, nu in Relaties > tab BV): `Werkmaatschappij` = eigen BV die factureert (BV-keuzes bij
  facturen, projecten, PO klant, bankrekeningen); `MDEBV` = hoort bij de MDE-groep (Liquiditeit, Betalingen klaarzetten;
  samen met Werkmaatschappij = "intern" bij Vragen aan AI).
- **Opgeheven**: de BV blijft bij oude facturen/projecten staan; in de keuzelijsten "(opgeheven)" achteraan
  (`BvOpgeheven` in `Services/IBvStructuurRepository.cs`, werkt ook zonder de kolom), niet bij "facturerende BV's" voor
  een nieuwe factuur, en telt niet meer standaard mee in Liquiditeit.
- **Financiën > BV-structuur** (`Components/Pages/BvStructuur.razor`, Financial/Directie): organigram in lagen (volgorde
  per laag met barycentra, zodat lijnen niet kruisen; haakse lijnen met percentage via `wwwroot/organigram.js`, SVG achter
  de kaarten, opnieuw getekend bij elke maatverandering),
  per BV KvK, btw, werknemers (WerkzaamBij), rekeningen, facturen; aandeelhouders toevoegen/wijzigen (geen kring:
  niet zichzelf of iets wat hij bezit), opgeheven per, en documenten (filestore StoreType 360 `BV-document`, alleen
  Financial/Directie; niet bij Relaties > Documenten). Lokaal: `BvStructuur__Geheugen=true`.
- **Afscherming bestanden** (`FilestoreService.MagSoortZien`, `MagBestand` in Program.cs): 300/301 HRM/Directie, 360
  Financial/Directie, 341 alleen afzender/ontvanger; geldt voor `/bestand/{id}`, `/bestand/{id}/download` en (nieuw,
  daar zat geen controle op) `/voorbeeld/{id}`. Beheer > Filestore toont die soorten alleen aan wie ze mag zien.
- **Liquiditeit per BV** (besluiten gebruiker 9-11-2026): BV kiezen in een kleine boom van de MDE-groep (alleen BV's
  die in de structuur hangen, niet opgeheven), met "met dochters" (standaard aan); standaard MDE Holding (5660) met
  dochters. Telt mee: bankrekeningen, openstaande facturen en btw van die BV's, en de vaste lasten van die BV's
  (**`VasteLastenBv_MariaDB.sql`**: `VasteLasten.BvID`, bestaande op MDE Automation; BV te kiezen in Vaste lasten).
  Facturen tussen de gekozen BV's tellen niet mee (`OpenstaandeFactuur.RelatieId`). Zonder vastgelegde structuur de
  oude knoppen, nu alleen MDE-groep zonder opgeheven (DE, FM, ME niet meer).
- **Relaties**: veld Naam bovenaan tab Adres (melding gebruiker: bij een nieuwe relatie kon je geen naam ingeven; "name"
  stond bij de verborgen kolommen). Lege naam wordt geweigerd; de lijst links ververst. Datumvelden als datumkiezer.
- **Nog niet** (volgende stappen): welke BV een inkooporder doet (Orders heeft geen BV-kolom), inkomende facturen per
  eigen BV, en het doorfactureren van uren en materialen tussen BV's.

## Uitgaande facturen: Genereer credit (18-11-2026)

Verzoek Edwin: een verstuurde factuur met één knop crediteren; de credit komt in de lijst.
- Een credit is hier een gewone factuur met een negatief totaal (`IsCreditnota`, PDF-titel "Creditfactuur"); er is geen
  koppelkolom tussen credit en factuur. `Services/FactuurCreditService.cs` (singleton):
  `MagNiet` (alleen een **verstuurde**, gewone factuur: geen proforma, geen credit), `Maak(origineel)` (puur, zonder
  database), `VraagAsync` (bevestigingstekst, met waarschuwing als een creditfactuur van dezelfde klant het nummer al
  in de omschrijving noemt, via `ZoekAsync` op het nummer), `MaakAsync` (maakt en bewaart met `BewaarAsync`, dus een
  nieuw nummer in de transactie) en `Uitkomst` (`CreditUitkomst(Id, Nummer, Melding)`).
- **De credit**: zelfde BV, klant, betalingstermijn, referentie, PO klant, project, btw verlegd en taal; datum vandaag;
  niet verstuurd; omschrijving "Credit factuur <nr>: <omschrijving>" (Engels: "Credit note for invoice <nr>: …"),
  opmerking "Credit van factuur <nr>.". Regels: tekstregel ongewijzigd; gewone regel **min het aantal**, zelfde prijs
  en korting; **urenregel wordt een gewone regel** "<werkorder> · <omschrijving> · <naam> · <uurtype> · <n> uur" met
  aantal -1 en het urenbedrag (een nieuwe regel zonder `Herkomst` reserveert geen uren: de uren blijven bij de
  oorspronkelijke factuur gereserveerd, bewust); oude regel met alleen een totaal: -1 x totaal.
- **Knop "Genereer credit"**: zijpaneel van `UitgaandeFacturen.razor` (naast Aanpassen/Versturen) en links onderin
  `VerkoopFactuurVenster` (`_wasVerstuurd`; nieuwe parameter `CreditGemaakt`, zonder ontvanger een melding in het
  venster). Eén bevestiging vooraf (het nummer is daarna vergeven). Daarna `NaCredit`: lijst verversen en de credit
  kiezen; valt hij buiten het filter, dan gaat hij open in het venster.
- **Btw van een credit** (`Models/VerkoopFactuur.cs`): Access kapte de btw naar beneden af, ook bij een negatief bedrag,
  waardoor een credit vaak een cent "negatiever" werd dan de factuur (21 van de 48 bestaande credits hebben dat). Voor
  een credit met factuurdatum vanaf `CreditSpiegeltVanaf` (18-11-2026) wordt nu naar nul afgekapt (`Spiegelt`), zodat
  credit = min factuur. Oudere credits (allemaal verstuurd, laatste van 17-11-2026) houden de oude regel, zodat hun
  bedragen en PDF gelijk blijven.
- Getoetst zonder te schrijven (scratchpad-console `credittoets`: facturen 2026184 met uren, pakbonregel en artikelen,
  2026224 en 2026222): regels en totalen precies gespiegeld. **Niet getest**: de knoppen zelf en het opslaan (schrijft
  een factuur met een nieuw nummer in productie).

## Uitgaande facturen: deelbetalingen (FactuurBetalingen, 5-11-2026)

Wens collega: een factuur deels betaald melden (Viscon betaalt 90%, houdt 10% in); onbetaald laten staan maakte
Liquiditeit fout. Tabel `FactuurBetalingen` (script `FactuurBetalingen_MariaDB.sql`): per factuur regels met datum,
bedrag (incl. btw, het deel voor die factuur), soort `bank`/`handmatig`/`afboeking`, banktransactie, opmerking.
`Services/IFactuurBetalingRepository.cs` (Geen, MySql, Geheugen via `FactuurBetalingen__Geheugen=true`).
- **Betaald blijft de vlag** waar alles op filtert. Toevoegen (`MaakRondAsync`) zet hem als de regels samen het
  bedrag halen (marge `Betalingsmatcher.Marge` = 1 euro), op de datum van de laatste regel. Weghalen zet hem nooit
  terug (kan met de hand betaald zijn); het venster zegt dan dat je het vinkje zelf weghaalt. Een betaalde factuur
  zonder regels (alles van vóór de tabel) telt als volledig betaald.
- **Betalingscheck**: open facturen tellen met hun restant (totaal min regels), zodat een latere betaling van de rest
  gewoon "Zeker" wordt. "Bedrag wijkt af" met minder ontvangen krijgt een vinkje = deelbetaling (`BetalingVoorstel.
  Deelbetaling`). Verwerken (`VerwerkAsync`) schrijft per ontvangst/factuur een bankregel (`Betalingsmatcher.Verdeel`:
  ontvangsten op datum over de facturen, rest bij de laatste) plus de crossref, en zet Betaald waar het rond is.
  Zonder tabel werkt alles als voorheen (`Repo.VerwerkBetalingenAsync`).
- **Factuurvenster**: blok Betalingen onder Stand van zaken; ontvangen (handmatig) of afboeken (opmerking verplicht)
  schrijft meteen weg en neemt daarna Betaald/DatumBetaald uit de database over (anders zette Opslaan hem terug).
  Bankregels komen alleen via de betalingscheck; ✕ op een bankregel haalt ook de crossref weg.
- **Lijst**: ◐ achter Bet bij deels betaald (wolkje: ontvangen/open), status in de zijkant, en het blok Betalingen
  toont de regels (anders de gekoppelde banktransacties zoals voorheen).
- **Liquiditeit** (`OpenstaandAsync`): restant in plaats van het hele bedrag zodra de tabel bestaat.
- Lokaal getest tegen de live database met de geheugenversie en tijdelijk alle rechten: 90% ontvangen, 10% afboeken
  (zonder opmerking geweigerd), weghalen, lijst/zijkant, en de betalingscheck met de echte Viscon-factuur 2026153
  (€ 113.647,61 van € 126.275,12, open € 12.627,51). **Niet getest**: het echte wegschrijven (MySql-versie,
  `MaakRondAsync`, crossref) en Liquiditeit; eerst het script draaien.

## Uitgaande factuur: ＋ Pakbon (4-11-2026)

Melding collega: "Importeren uit pakbon bestaat niet meer". Nooit overgezet (analyse: in 2024-2026 niet gebruikt).
Nu in `VerkoopFactuurVenster` naast ＋ Artikel/＋ Uren: zoekvak met de pakbonnen (`IPakbonRepository.ZoekAsync`,
begint met de klant van de factuur, anders de nieuwste 30), klik = zoals Access' `PakbonZoeken.Importeer`: kopregel
"Pakbon: PS-…", per pakbonregel code + omschrijving met het aantal (MDE-artikel: verkoopprijs project, anders 0 en
een melding), daarna een lege regel. De PakbonID wordt niet in `InvoiceHours` bewaard (Access deed dat wel; nergens
gebruikt). Lokaal getest tegen de live database op een nieuwe factuur (Annuleren, niets opgeslagen).

## Ureningave: verwijderen zonder vraag, Ctrl+Z zet terug (24-11-2026)

Wens gebruiker. `Ureningave.Verwijder` vraagt niets meer: `DeleteAsync`, de regel op de stapel `_verwijderd`, en een
melding met de knop Ongedaan maken. `OngedaanMaken` (`[JSInvokable]`) zet de bovenste terug met `AddAsync` (dus met een
**nieuw Uren-id**, en alleen de velden die het scherm schrijft). Ctrl+Z komt van `mdeUndo` in `App.razor`: een
keydown-luisteraar op het document die de aangemelde pagina aanroept (`mdeUndo.aan(ref)` in de eerste render, `uit` in
`Dispose`), behalve in een invoerveld waar iets in staat (daar hoort Ctrl+Z bij het typen) en als de bevestig-dialoog
open staat. De stapel leeft zolang het scherm open is, over dagen en werknemers heen; terugzetten gaat naar de dag en
werknemer van de regel zelf.

## Ureningave: losse regels kopiëren (4-11-2026)

Wens collega: een regel (of een selectie) naar een andere dag kopiëren. Elke regel heeft een vinkje (kop = alles)
en een knopje ⧉. Zijn er regels aangevinkt, dan wordt "Kopieer dag" "Kopieer 2 regels"; Plak wordt dan
"Plak 2 regels". Een dag of regels, niet allebei; het gekopieerde blijft staan (meer dagen plakken), ook naar een
andere werknemer, zoals Plak dag. `UrenService.PlakRegelsAsync` controleert elke kopie met `ValideerAsync` (Plak dag
doet dat niet, zoals de VBA) en slaat een regel met bv. een gesloten werkorder over met de reden in de melding;
`SourceUrenId`/`GeneratedByRule` gaan niet mee. Gekopieerd worden de regels zoals ze op het scherm staan (geen nieuwe
query). Lokaal getest in demo-modus (JsonDemoRepository, eigen contentRoot): 2 regels, ⧉, alles, Plak dag.
Niet getest: de overgeslagen regel (de demo heeft geen gesloten werkorder).

## EEPROM volgens ETG.2010 (agent 1.25.0, 30-10-2026)

Een collega vergeleek met zijn M-Pede Tool Configurator wat `mde.eeprom` op een WJ1 schreef met een ETG.2010-
referentie (document: `MDE-Automation/M-Pede-tool-configurator`, `docs/eeprom-tool-etg2010-changes.md`, privé
repo). Verschil: 3 bytes. Aangepast in `taken/sii.py` en `_werker_eeprom` (`taken/mde.py`):
- **General, Flags (byte 0x0B)**: bit 0 `StartToSafeopNoSync`, bit 1 `Type/@UseLrdLwr`, **bit 2
  `Mailbox/@DataLinkLayer`** (de WJ1 heeft dat: 0x00 -> 0x04), bit 3 `Info/IdentificationReg134`, bit 4
  `Info/IdentificationAdo` (adres op 0x12). Ook EBusCurrent, ImgIdx, EoE, en `Physics` H = Fast Hot Connect (4).
- **PDO-flags**: 0x0002 PdoDefault voor elke PDO met een `@Sm` (0x0011 -> 0x0013), plus Virtual, DependOnSlot(Group),
  OverwrittenByModule. Alleen PDO's met een `@Sm` komen erin, en elke PDO krijgt een eigen categorie.
- **DC-categorie** (60) per `Dc/OpMode`, `ConfigData2` (woord 0x28-0x2F met eigen CRC), `<Eeprom><Category>`,
  SM-enable met Virtual/OpOnly. Categorieën oplopend op type.
- **Bij herschrijven**: de alias (woord 4) uit het ESI telt als 0; die van de slave blijft, behalve bij een lege
  chip (vendor 0 of 0xFFFFFFFF), een kop met foute checksum of 0xFFFF. Geeft de app geen serienummer (0), dan blijft
  dat van de slave (niet 0xFFFFFFFF). Apparaatspecifieke categorieën (1-9, kalibratie) van de slave gaan mee;
  leverancier-/applicatiespecifieke (>= 0x0800 of bit 15) die het ESI niet heeft geven een waarschuwing in het log.
  De slave wordt gelezen tot de End-markering (`_lees_sii`), niet de hele chip. Na End blijft alles staan (punt 7
  van het document, optioneel, niet gedaan: kost veel schrijfacties).
- **Getoetst**: WJ1-ESI uit de filestore -> byte voor byte gelijk aan de referentiegenerator van de collega tot en
  met End; t.o.v. de oude versie precies 0x111, 0x15C, 0x188. Werker met een nep-EEPROM: lege chip, nog eens
  (niets te schrijven, sn blijft), alias 12 + categorie 3 + 0x0801, alias 0xFFFF, foute CRC, vergelijken. **Niet op
  de print**: daar met de Configurator "Compare with slave" na vullen moet een lege lijst geven.

## Phasing: statisch of dynamisch (Preset) (agent 1.24.0, 29-10-2026)

- `drives.phasing` heeft `methode`: **statisch** (zoals voorheen, `tests.commutation`) of **dynamisch**
  (`tests.dynamic_forced_phasing`, MotionLab's dynamic phasing): Id-stroom in open lus, één omwenteling vooruit en
  één terug op `frequentie` (standaard 0,03 Hz = 33 s/omw), de drive meet met monitoring het verschil tussen
  COMMU_ANGLE_VALUE en COMMU_ANGLE_REF_VALUE. Alleen bij SUCCESS zet de agent zelf COMMU_PHASING_MODE = 2 (No phasing,
  in MotionLab "Preset") en COMMU_ANGLE_OFFSET / COMMU_ANGLE_REF_OFFSET op de gevonden hoek, dan store. ingeniamotion
  zou ook bij WARNING (asymmetrie > 10 %, meestal te snel) toepassen; daarom `apply_changes=False`.
- Eis: absolute encoder als commutatie- én referentiesensor (anders TestError, met uitleg in de melding).
- `stroom` (A) optioneel; leeg = 40 % van MOT_RATED_CURRENT (80 % bij een vertraging), zoals ingeniamotion.
- App: keuze Methode bij de test Phasing, met frequentie en stroom bij Dynamisch. De phasing-knop bij Nulpunt
  (`drives.nulpunt`) is nog alleen statisch.
- Alleen met mocks getest (geen drive in handen).

## Projectteam: rollen per project (28-10-2026)

- **Projecten ▸ tab Team** (`Components/ProjectTeam.razor`): per rol een regel met de teamleden als chips (✕ = weg) en
  een keuzelijst "+ persoon…"; een rol mag meerdere personen hebben. Elke wijziging gaat meteen naar de database.
  Bij de rol "Projectleider" staat de projectleider van de projectkaart (`ProjectResponsible`) als voorstel; niet
  automatisch gekoppeld. Voor iedereen die Projecten mag openen.
- **Tabellen** uit `ProjectTeam_MariaDB.sql`: `ProjectRollen` (Naam, Volgorde, Actief; 8 standaardrollen) en
  `ProjectTeam` (ProjectID, RolID, WerknemerID, uniek per drietal). Zonder script: melding in de tab.
- **Rollen beheren**: Beheer ▸ Tabellen ▸ Projectrollen, via de algemene beheertabel (`BeheerTabellen`, sleutel
  `projectrollen`). `BeheerTabel.SorteerOp` (nieuw) sorteert op een getalkolom. Een rol die in een team staat kan niet
  weg (verwijzing); niet actief = niet meer te kiezen, bestaande leden blijven zichtbaar.
- Lokaal testen zonder te schrijven: `ProjectTeam__Geheugen=true` (`GeheugenProjectTeamRepository`).

## Motorstroom en encoderstatus in de drive-testen (agent 1.23.0, 27-10-2026)

- **Motiontest en dual motion** meten per beweging de motorstroom |Iq| (`get_actual_current_quadrature`,
  CL_CUR_Q_VALUE): max, gemiddeld en RMS (`_ingenia.Stroommeter`). Via SDO in de bewaakloop (±20-40 ms), dus een
  heel korte piek kan ertussen vallen. Optionele grens `maxStroom` (A, invoer "Max. stroom" in de app; leeg =
  alleen meten). Resultaat: `imax/igem/irms` per beweging (dual: met de drive-positie erachter) en `stromen`.
- **Encodertest** bewaakt de foutbuffer en het statuswoord (`_ingenia.Foutbewaking`): elke nieuwe melding van de
  feedbackmodule (0x73xx, bv. 0x7381 "BiSS-C warning bit active in absolute encoder 1") keurt af, ook een
  waarschuwing (encoder niet goed uitgelijnd). Andere meldingen staan alleen in `meldingen`, want de test zet
  zelf een paar foutopties tijdelijk op waarschuwing. Resultaat: `encoderstatus` ok/waarschuwing/fout.
- Alleen met mocks getest (geen drive in handen).

## Projecten ↔ PO klant (27-10-2026)

Wens collega: vanuit een project naar de PO van de klant klikken en terug.
- **Deep links**: `projecten?project=<id>` opent dat project (filter op het projectnummer, `OpenUitUrl` in
  `Projecten.razor`); `financien/po-klant?po=<id>` opent die PO (`PoQuery` in `PoKlanten.razor`).
- **Projecten**: boven de tabs chips "PO klant: PO <nummer> · € bedrag" (✓ = volledig gefactureerd), via
  `POFilter.ProjectId` (`IPOKlantRepository.ZoekAsync`; zonder kolom `Project-id` geen PO's). Alleen voor
  `Ik.MagFinancien`, want PO klant staat onder Financiën en de MainLayout blokkeert `/financien/*` anders toch.
- **PO-venster**: onder het projectveld "Project openen ↗", in een nieuw tabblad zodat de PO open blijft.
- Lokaal getest met PO 148 / project 1929 (heen en terug). Op 27-10 hingen pas 2 PO's aan een project.

## Nieuwe versie aankondigen (27-10-2026)

Wens gebruiker: bij publiceren een melding op ieders scherm, zodat werk afgemaakt kan worden. `Services/OnderhoudMelding.cs`
(singleton, alleen in het geheugen: na de herstart vanzelf weg, anders 10 min na het tijdstip) + `Components/Layout/
OnderhoudBalk.razor` in Main-, Mobiel- en ScanLayout: oranje balk bovenin (sticky) met aftelklok, laatste minuut rood, daarna
"wordt nu bijgewerkt" (rood, pulserend); komt meteen binnen op open schermen (event), geluidje eenmaal (`mdeBerichtGeluid(0,0)`),
niet weg te klikken. Zetten:
- **`service-herstarten.bat`** vraagt vóór het stoppen (alleen als de service draait) "Over hoeveel minuten stopt de app?"
  (Enter = 3, 0 = niet), doet `POST http://127.0.0.1:5010/onderhoud/aankondigen?minuten=n` en wacht met `timeout` (toets =
  nu door). Poort 5010 staat vast in het script.
- `/onderhoud/aankondigen` en `/onderhoud/intrekken` (Program.cs) alleen vanaf de server zelf: loopback en geen
  X-Forwarded-For/X-Original-For (via Caddy dus altijd 403). Antwoord noemt hoeveel schermen open zijn (balken tellen zich).
- **Beheer ▸ Systeem ▸ Nieuwe versie aankondigen** (`/beheer/onderhoud`, Beheer of Directie): minuten + extra tekst,
  Aankondigen / Intrekken.
Lokaal getest: POST gaf "1 scherm(en) open gewaarschuwd", balk meteen zichtbaar met klok, via X-Forwarded-For 403, Intrekken.
Mogelijke verbetering: eerst publiceren naar een aparte map terwijl de app draait en dan pas stoppen en wisselen
(nu valt de hele `dotnet publish` in de stilstand).

## Bestellingen: zoeken in bestelregels (27-10-2026)

Wens gebruiker: zoeken door de regels (items) van alle bestellingen in een groot apart venster. Knop **🔍 In regels…**
naast "+ Nieuwe bestelling" opent `Components/BestelZoekVenster.razor` (`.brz-*`, 110rem × 88vh; eerst `.bz-*`, maar dat voorvoegsel is van Bezoekverslagen: `.bz-regel` = flex-wrap, waardoor elke cel onder de vorige kwam). Zoekvak bovenin (na 400 ms
rust of Enter), eronder een platte tabel: **één regel per treffer** (wens gebruiker: alles op 1 regel) met PO · leverancier ·
status · datum · aantal · artikelnummer · omschrijving · MDE · prijs · totaal · opmerking; vaste kolombreedtes
(`table-layout: fixed`, colgroup), afgekapt met "…" en de volledige tekst in het wolkje. Bij meerdere regels van dezelfde
PO staan PO/leverancier/datum op de vervolgregels grijs (`vervolg`) en de eerste regel krijgt een bovenlijn. `IBestelRepository.ZoekRegelsAsync(zoek,
max, metGeannuleerd)`: Orderitems ⋈ Orders ⋈ Relations ⋈ OrderState, alle woorden moeten voorkomen in Partnumber /
Description / MDE_ID / Remark / leveranciersnaam / orderomschrijving / PO-nummer, `ToBeDeleted` weg, geannuleerde alleen
met het vinkje, nieuwste PO eerst, max 500 regels (`BestelregelTreffer` in Models/Bestelling.cs). Dubbelklik op een regel (of
Enter) sluit het venster en roept `OpenOrder(id)` aan; die zoekt nu met
max 500 omdat LIKE op het nummer ook PO-18123 bij "123" vindt. Buiten het venster klikken sluit het niet (wens gebruiker); ✕ of Esc. Lokaal getest ("coax": 15 regels in 14 bestellingen, alleen lezen).

## Bestellingen: popup Nieuwe bestelling (16-10-2026)

Op verzoek: "+ Nieuwe bestelling" opent `Components/NieuweBestellingVenster.razor` (was een blok met twee lange
keuzelijsten). Links leverancier, rechts werkorder; leeg zoekveld = wat deze werknemer de laatste tijd gebruikte
(`IBestelRepository.RecentGebruiktAsync`: Supplier en Workorder-id uit Orders op Created by, nieuwste eerst), typen zoekt
op alle woorden (leveranciers; open werkorders op nummer, omschrijving, project, klant). Pijltjes + Enter kiezen en gaan
door naar het volgende veld, daarna staat de focus op Aanmaken; Ctrl+Enter = aanmaken, Esc = sluiten. Werkorder mag
leeg ("Zonder werkorder"); "Uitgebreid zoeken" opent de bestaande `WerkorderKiezer` (ook gesloten, Recent, Persoonlijk).
Aanmaken zelf is ongewijzigd (`NieuweBestellingAsync`). Lokaal getest zonder op Aanmaken te drukken (zou in de echte
database schrijven).
**Alleen werkorders met `Workorders.InkoopToegestaan <> 0`** (besluit gebruiker; waarden -1/1 = ja, 0/NULL = nee):
`Workorder.InkoopToegestaan` (uit `WorkorderQuery`, ontbreekt de kolom dan ja). Geldt in de popup (lijst en
`WerkorderKiezer AlleenInkoop`), in de keuzelijst Werkorder van het orderformulier (`_werkorders`; de huidige werkorder van
een bestelling komt er per bestelling bij met "(geen inkoop toegestaan)" of "(gesloten)", `WerkorderLijst`) en als controle
bij opslaan van `Workorder-id` en bij aanmaken (`WerkorderNiet`).

## Nacalculatie (19-10-2026)

`/financien/nacalculatie` (Financiën ▸ Facturen ▸ Nacalculatie én Projecten ▸ Rapporten ▸ Nacalculatie, recht Financial),
`Components/Pages/Nacalculatie.razor` + `Services/INacalculatieRepository.cs`. Overgezet van Access' formulier
`_Nacalc_Analyse` met de rapporten Kostenoverzicht totaal, Directe PO's, Materials, Hours (per jaar) en Hours details
(Combinatierapport = tab **Alles**, afdrukken met `@media print`). Links projecten zoeken (klant / projectnummer of
omschrijving, onthouden per pc via `mdeOpslag`) en aanvinken, eventueel werkorders (geen = alle); `?project=` en
`?werkorder=` zoals Access' OpenArgs.
- **Rekenregels = de MariaDB-views `_Nacalc_*`** (dezelfde als Access). `_Nacalc_Totaal` rekent altijd alles uit (± 3,5 s);
  daarom worden de bladeren gefilterd op werkorder opgevraagd (< 0,1 s): `_Nacalc_Uurkosten_Overview`,
  `_Nacalc_ProjectMaterials_TotalPerSupplier_Ordered`, `_Nacalc_Orders_Overview`. Besteld = orderregels bij status 4-6,
  gefactureerd = gekoppelde inkoopfacturen (ook bij geannuleerde orders; die staan doorgestreept in de lijst als ze een
  factuurbedrag hebben). Materiaal = projectmaterialen "vrijgegeven voor bestellen" tegen vastgestelde of geschatte
  kostprijs (0 bij `MateriaalKostenNietMeenemen`). Uren: tariefsoort 1 = reisuur + km, 2-5 = werkuur, overige 0.
- **Nieuw t.o.v. Access**: kolom **Inkoop** = per bestelling het gefactureerde bedrag, zonder gekoppelde factuur het
  bestelde; **Totaal** = inkoop + materiaal + uren (de opbouw van het Access-rapport zelf was niet te zien, alleen de
  query). En **uren zonder kostprijstarief** worden getoond (de view laat ze stil weg): sinds 2024 1.945 regels / 6.113 uur,
  waarvan 1.519 buiten alle tariefperiodes, 165 precies op een begindatum (de view eist `StartDatum > Begindatum`) en 261
  van 5 werknemers zonder tarief.
- Getest met project 223159 (getallen gelijk aan `_Nacalc_Totaal`), rechten tijdelijk lokaal opengezet en teruggezet.

## Bestellingen: regels uit een screenshot of PDF (19-10-2026)

Bestellingen ▸ regels ▸ Importeren ▾ ▸ **📷 Uit screenshot of PDF** (`Components/ScreenshotVenster.razor`,
`Services/BestelregelLezer.cs`, via `BedrockClient`). Plakken (Ctrl+V na Win+Shift+S), kiezen of slepen; een PDF gaat als
document met citations. Een geplakte afbeelding gaat **als stroom** naar .NET (`wwwroot/klembord.js`: paste-event bewaart de
bytes, seintje `AfbeeldingGeplakt`, daarna `mdeKlembord.afbeelding()` → `IJSStreamReference`; de bytes zelf teruggeven,
níet `DotNet.createJSStreamReference`, dat wikkelt Blazor zelf al in). Grote berichten in één keer gaan niet over SignalR.
Voorbeeld met nagerekende regels (aantal × prijs vs. regeltotaal, ⚠), MDE-nummer via `ZoekPlakArtikelAsync`, verzendkosten
als optionele regel, omrekenen incl→ex btw **standaard uit** (de AI gokte "incl. btw" bij Hoffmann zonder dat het er
stond; nu alleen een waarschuwing). Opdracht: artikelnummer letterlijk ("478450 0,5"), merk tussen haakjes achter de
omschrijving. Getest met een Hoffmann-winkelwagen (6 regels, alles goed, 4,6 s); Toevoegen niet aangeklikt (zelfde
`BewaarRegelAsync` als Plakken uit klembord).

## Artikelen ▸ Leveranciers (19-10-2026)

Tabblad Leveranciers in `Components/Pages/Artikelen.razor` (Access: subformulier ArtikelSupplier en
ArtikelenLaatstBesteld). Tabel `ArtikelSupplier`: leverancier, voorkeur (`PreferedSupplier`, Access schrijft -1),
bestelnummer, VE (`VerpakkingsEenheid` = VE-ID als tekst, standaard 2 = st), stuks per VE, prijs per VE, korting als
fractie (0,6 = 60 %; invoer "60" of "60%" wordt 0,6). Prijs per stuk = prijs/VE ÷ stuks × (1 − korting). Opslaan per
veld; toevoegen via zoeken in leveranciers (`IRelatieRepository.ZoekAsync` met alleen leveranciers); de eerste wordt
voorkeur. In plaats van Access' vraag "algemene prijzen updaten?" een knop zodra de kostprijs afwijkt van de hoogste
leveranciersprijs (zoals Artikel_MaxInkoopprijs, afgekapt op 3 decimalen): `ZetKostprijsAsync` (verkoop = kostprijs +
toeslag; toeslag 0 = niets doen) plus twee regels in `ArtikelPrijsHistory` zoals Access' LogKostPrijs. Laatst besteld
uit de view `@LaatstBesteldeArtikelen`, PO opent in Bestellingen. Rechten = `MagBewerken` van het artikelscherm.
Getest lokaal alleen lezend (artikel 830 gelijk aan Access); toevoegen, wijzigen, weghalen en kostprijs bijwerken zijn
niet tegen de database getest.

## Broodjes bij het Kaeswienkeltje (24-10-2026)

Wens gebruiker: op vrijdag bestellen we broodjes bij het Kaeswienkeltje (Tholen, 0166 603 018, info@kaeswienkeltje.nl).
Besluiten: iedereen mag voor iedereen bestellen (ook inleen, ook een gast) en de lijst mailen ("verantwoording regelen we
onderling"); MDE betaalt; prijzen in beeld (later misschien beperken); vrijdag tot 11:00, daarna telefonisch; ook
bruikbaar voor een klantbezoek (losse lijst).
- Tabellen `BroodjesAssortiment`, `BroodjesLijsten`, `BroodjesBestellingen` (**`Broodjes_MariaDB.sql`, zelf draaien**),
  `Services/IBroodjesRepository.cs` (Geen / Geheugen via `Broodjes__Geheugen=true` / MySql) met `BroodjesRegels`
  (vrijdag van de week; za/zo = volgende week; sluitingstijd 11:00). **Sluitingstijd nu 9:30**
  (`BroodjesRegels.Sluitingstijd`; 10:00 sinds 6-11-2026, 9:30 sinds 13-11-2026, wens gebruiker). De tijd wordt bij het
  aanmaken van de vrijdaglijst in `BroodjesLijsten.SluitOp` gezet: een lijst die al bestond houdt zijn oude tijd.
- **Assortiment** (`Services/BroodjesAssortimentService.cs`): hun webshop is WooCommerce, de openbare Store API
  (`/wp-json/wc/store/v1/products?per_page=100&page=N`, header X-WP-TotalPages) geeft naam, prijs (in centen,
  `currency_minor_unit`), categorieën (HTML-entiteiten en zachte afbreekstreepjes), korte omschrijving, voorraad. Alleen
  producten in een lunchcategorie (`Broodjes:Categorieen`, stukjes van namen) komen mee: ca. 139 van de 280; de winkel
  (vleeswaren per ons, kaas, noten, wijn, jam) niet. Groep in de keuzelijst via een vaste volgorde (warm gaat voor koud).
  Vanzelf bijgewerkt bij het openen van /broodjes als het ouder is dan 7 dagen (een tweede scherm wacht op het eerste),
  of met ↻. Wat van de site verdwijnt wordt `Leverbaar = 0`, niet gewist; `Verborgen` is een eigen keuze die blijft
  (nog geen knop voor). Een bestelling bewaart naam en prijs zoals ze toen waren.
- **Pagina `/broodjes`** (menu Werknemers ▸ Lunch): tabs met de vrijdaglijst van deze week (bij openen aangemaakt) en
  losse lijsten van de afgelopen week en later (+ Losse lijst: datum en waarvoor). Links bestellen (voor wie: werknemers
  incl. inleen, of een gast met vrije naam; groepknoppen, zoeken; niet gevonden = als vrije tekst zonder prijs), rechts
  de lijst per persoon (eigen naam geel, "jij"), ✕ met bevestiging als het niet van jou is of al gemaild/gesloten, totaal
  per product en in euro. Na vrijdag 11:00: oranje balk met het telefoonnummer en een vinkje "Ik heb gebeld; toch op de
  lijst zetten".
- **Mailen**: tekst gemaakt (totaal per product, per persoon met opmerkingen), aanpasbaar; Aan = `Broodjes:Mail`
  (standaard info@kaeswienkeltje.nl); met de eigen Gmail-handtekening (zoals de factuurmail); `GemaildOp/Door` en een
  waarschuwing bij nog eens mailen. Zonder Gmail-toegang: melding + "Tekst kopiëren".
- **Bovenbalk** (`Components/Layout/BroodjeKnop.razor`, links van het lampje): 🥖 op donderdag en vrijdag. Op vrijdag
  vóór 11:00 bij het openen van de app een wolkje "Het is vrijdag!" (stokbroodje wiebelt) als je nog niets op de
  vrijdaglijst hebt (`HeeftBesteldAsync`); "Niet nodig", "Broodje bestellen" of naar /broodjes gaan onthoudt de
  browser voor die dag (`broodje-herinnering-<wn>-<yyyyMMdd>`).
- Lokaal getest met de geheugen-opslag op een zaterdag: assortiment echt van de site, gast bestellen, vrije tekst, losse
  lijst, mailvenster (niet verstuurd). **Niet getest**: het stokbroodje en de vrijdagherinnering (alleen do/vr en met
  inloggen), de gesloten-stand na 11:00, echt mailen, de MySql-opslag.

## Verbeterverzoeken: lampje in de bovenbalk (22-10-2026)

Wens gebruiker: collega's dienen ideeën in via een knop in de bovenbalk; iedereen ziet de lijst, Directie wijzigt en zet
de status. Tabel `Verbeterverzoeken` (**`Verbeterverzoeken_MariaDB.sql`, zelf draaien**), `Services/IVerbeterRepository`
(Geen / Geheugen via `Verbeter__Geheugen=true` / MySql). `Components/Layout/IdeeLampje` (💡, naast de bel): tekstvak,
de huidige pagina gaat mee, indiener = `Ik.WerknemerId` (op een werkplek de gekozen medewerker, plus de werkplek-
naam). Directie ziet het aantal 'nieuw' op het lampje (hoogstens elke 30 s geteld, bij navigeren). Pagina
`/verbeterverzoeken` (Beheer > Verbeteren): filter open/gedaan/afgewezen/mijn/alles en zoeken; Directie wijzigt tekst,
status (nieuw, gepland, bezig, gedaan, afgewezen) en reactie in de tabel, meteen opgeslagen (ook in `Wijzig` gecontroleerd).
Niet verwijderen: afwijzen. Lokaal getest met de geheugen-opslag (indienen, lijst, status wijzigen).
**Schermafdrukken** (22-10-2026, verzoek collega): in het idee-venster Ctrl+V (na Win+Shift+S) of "kies een bestand",
hoogstens 3, 10 MB, voorbeeld met ✕. `mdeKlembord.koppelPlakken` hangt aan het hele venster (tekst plakken in het vak
blijft gewoon werken: `GeenAfbeelding` doet niets). Pas na indienen naar de filestore (`FilestoreService.ToevoegenAsync`,
**StoreType 340**, MasterID = VerzoekID, naam "schermafdruk <id>-<n>.png"). Lijst: plaatjes via `bestand/<id>`
(`Verbeterverzoek.Schermafdrukken`, GROUP_CONCAT in `LijstAsync`). Plakken lokaal getest; versturen niet (echte filestore).
**Fout na uitrol** (verzoek 20): FileStore.StoreType heeft een FK naar `FileStoreType`; 340 stond er niet in, dus elke
schermafdruk werd geweigerd. `Verbeterverzoeken_Schermafdruk_MariaDB.sql` (INSERT IGNORE 340) moet gedraaid worden; ook
in `Verbeterverzoeken_MariaDB.sql` opgenomen. **Let op bij een nieuwe StoreType: altijd ook in FileStoreType zetten.**
De melding noemt nu de echte reden en logt de fout.
Bericht aan de indiener (zelfde dag, op verzoek): bij een nieuwe status of reactie maakt `BerichtAanIndiener` een
melding (tabel Meldingen, soort `verbeter`, OrderID = verzoek, max. 250 tekens) en geeft `MeldingSignaal`; de bel toont
💡 met een link `verbeterverzoeken?verzoek=<id>` (dat verzoek uitgelicht, filter "alles"). Niet aan jezelf, niet bij een
tekstcorrectie. Niet getest met echte meldingen (zou in de database schrijven).

**Producten > Techniek alleen Directie** (zelfde dag): de drie Techniek-blokken staan in een `fieldset disabled`
(`MagTechniek`), en `ZetTechniek`, `ZetStapZichtbaar`, `ZetMetParameters`, posities en parametersets controleren het
ook zelf. Uitzetten van een stap of techniek vraagt bevestiging (`BevestigUit`; Annuleren bouwt de vinkjes opnieuw op
met `_techniekVersie`).

## Melding: oude MDE Agent op deze pc (21-10-2026)

`Services/AgentUitgave` (singleton) leest de hoogste `MdeAgent-setup-<versie>.exe` uit `Productie:AgentMap` (standaard
`\\172.16.1.4\data\software\MDE Apps\MDE Agent\uitvoer`, waar `publiceer-z.bat` hem neerzet; submap `oud` telt niet),
10 min onthouden. `Components/AgentVersieMelding` (bovenin `ExemplaarWerk`, dus Test PCB en Producten > Programmeren)
toont een oranje melding als de versie uit `/health` lager is. Share onbereikbaar = geen melding. Het serviceaccount van
de app moet die share kunnen lezen (zelfde share als de filestore). Dus: eerst `publiceer-z.bat`, dan ziet iedereen het.

## Taak blijft 'bezig' bij de agent (agent 1.20.2, 21-10-2026)

Melding collega (Swivels testen): de app zegt dat er nog een taak loopt, alleen de service herstarten hielp. Twee oorzaken:
- De app verliest de taak (pagina vernieuwd, venster dicht, recept met `bediening` wacht op Klaar): de agent doet er één
  tegelijk en weigert de volgende met 409 "Er loopt al een taak (naam, id)". Nu vraagt `VoerTaakUit` dan of die taak
  gestopt mag worden (`StopAchtergeblevenTaak`: POST /jobs/<id>/stop, tot 15 s wachten) en start daarna opnieuw.
- Een stil vastgelopen werkproces: `coe._draai` keek alleen naar de time-out als er een regel binnenkwam. Nu bewaakt de
  draad `doorgeven` time-out en Stop los van de uitvoer (scratchpad `draaitoets.py`: time-out 2 s, Stop coe 1 s, Stop mde 9 s).
  Werkprocessen sluiten na het resultaat af met `os._exit` (`__main__`): een draad die op stdin wacht (mde, ecat.io)
  kan het normale afsluiten van Python laten hangen.

## Node-adressen schrijven veilig gemaakt (agent 1.20.1, 21-10-2026)

Incident: twee robots met een Everest (drive B) die daarna onbereikbaar was voor de app, MotionLab en firmware laden
(drive vervangen). Historie product 83, 21-10 11:34: "node-adressen schrijven: MISLUKT — positie 1: EEPROM write error;
positie 2: EEPROM leest 0 terug in plaats van 31; positie 4: EEPROM leest 128 terug in plaats van 33". Oorzaak in
`ecat_alias._schrijf_alias`: alias (woord 4) schrijven, 50 ms, **checksum (woord 7) schrijven**, en pas dan controleren.
Kwam het alias er verkeerd in, dan paste de checksum niet meer bij de kop; na spanning uit/aan negeert de ESC de
EEPROM-kop (PDI niet actief), dus geen mailbox: MotionLab en FoE zien de drive niet. Vermoedelijke aanleiding van het
verkeerd schrijven: een tweede master tegelijk (MotionLab open) of een te korte wachttijd.
Nu: wachten op EEPROM-bit "bezig" (0x0502 bit 15), alias teruglezen; klopt het niet, dan het oude alias terugzetten en de
checksum niet aanraken; pas daarna de checksum, teruglezen, en de hele kop nog eens controleren. Melding "NIET de spanning
eraf halen" als terugzetten of checksum mislukt. De bevestiging in de app vraagt MotionLab/TwinCAT eerst te sluiten.
Getest met een nagebootste EEPROM (scratchpad `aliastoets.py`), niet op een echte drive.
Herstel van een drive met alleen een kapotte checksum: los aansluiten, Node-adressen lezen (checksum ok = false), het
gewenste nummer opnieuw schrijven, spanning uit/aan. Werkt alleen als de ESC de EEPROM zelf beheert (geen emulatie).
**22-10-2026: agent 1.20.2 uitgerold; beide Everests op deze manier hersteld en weer bereikbaar (gebruiker).**

## ISMC/Mosrac: parameterlijst van de fabrikant inschieten (agent 1.27.0, 18-11-2026)

Wens gebruiker: het inschieten (Test PCB ▸ Parameters laden) werkte niet met
`Z:\Projects\MDE\223159 Multipede\40. Software\Servo\Parameters\Mosrac\MPRA-2_v0.0.1.txt`. Oorzaak: `coe.parameters`
las alleen onze eigen JSON met SDO's; dit bestand is de **Export** uit ISMC/Mosrac Application Studio.
- **Formaat**: kop `ID,Name,Vcur,Vdef,Vmin,Vmax`, dan regels `0xIIIISSSS,naam,waarde` (ID = index << 16 | subindex);
  meerdere getallen op een regel = opvolgende subindexen (filters 0x200C..0x2011: 5 of 6 coëfficiënten, klopt met het
  ESI); tekst (versies, naam) en lege waarden vallen weg; er zat één los NUL-teken in. Geen datatypes en geen
  lezen/schrijven-kenmerk: het is een dump van alles wat de software toont (378 getallen in dit bestand).
- **Agent** (`MdeAgent/mde_agent/taken/coe.py`, blok "Parameterlijst van de fabrikant"): `voer_uit` herkent het
  bestand (`is_parameterlijst`, anders JSON zoals voorheen), `lees_parameterlijst` -> regels + kop (vendor en
  productcode uit 0x1018, naam, firmware) en werker-opdracht `lijst` (`_werker_lijst`): per object **eerst lezen**
  (geeft de lengte en de huidige waarde), **alleen schrijven wat anders is** in dezelfde lengte, teruglezen. Een lijst
  met een andere productcode dan de drive wordt geweigerd. Drie groepen gaan niet mee (`_lijst_soort`):
  `_LIJST_MEETWAARDE` (status, meetwaarden, identiteit, 0x2300-0x23FF; stil), `_LIJST_COMMANDO` (controlword,
  doelwaarden, uitgangen 0x60FE, opslaan/fabrieksinstellingen 0x2601-0x2603, encoder wissen 0x2104, kalibratie starten
  0x2101) en `_LIJST_EXEMPLAAR` (commutatie-offset 0x2102, 0x2121, 0x2423, hall-hoek 0x213E, 0x213A, nulpositie 0x211A,
  home-offset 0x607C, 0x2410/0x2411, CAN-adres 0x2401, slave-adres 0x2425): **besluit van mij, aan de gebruiker gemeld**;
  de waarde van een andere drive kan de motor verkeerd laten commuteren. Een afwijkende exemplaarwaarde staat in het
  logboek en in `exemplaar` van het resultaat. Schrijven geweigerd met "alleen lezen" = overslaan (een meetwaarde die
  niet in mijn lijst staat); andere aborts en een teruggelezen verschil = afwijking.
- **Opslaan**: `LIJST_OPSLAAN` = 0x2602 "Save parameter to eeprom" = 1 (0x1010 staat niet in het ESI van deze drive);
  altijd, ook als alles al gelijk was. **Aanname**: de waarde 1 en het gedrag daarna staan niet in de handleiding.
  De handleiding zegt wel dat EEPROM-waarden pas gelden na uit- en inschakelen; daarom zegt de melding: drive uit en
  aan, daarna Vergelijken.
- **Vergelijken** (`vergelijk=true`, niets schrijven): zelfde resultaatvorm als de Ingenia-compare (`afwijkend`,
  `alle` met id/dtype/verwacht/gelezen/gelijk), dus hetzelfde venster. Een alleen-lezen object dat niet in
  `_LIJST_MEETWAARDE` staat en anders is, verschijnt hier wel als verschil (pas bij schrijven blijkt dat het niet kan).
  Met een JSON-parameterset kan vergelijken niet (duidelijke melding).
- **App**: `ExemplaarWerk.LaadParameters` (CoE: time-out 450 s; bij een lijst een eigen uitkomstregel met "gewijzigd"
  en het aantal exemplaarwaarden) en `VergelijkParameters` (CoE-tak: `coe.parameters` zonder dictionary); de knop
  Vergelijken staat nu ook bij CoE-drives. `Producten.razor`: de bestandskiezer van een parameterset neemt ook .txt.
- De werkwijze van de afdeling (`MPRA Instellen.docx`, Joint 3): import, herstart, **Angle Verification**, download.
  De commutatie wordt daar dus per exemplaar gekalibreerd; dat blijft na het inschieten nodig.
- Getest **droog** (scratchpad `ismc_partoets.py` en `ismc_partoets2.py`: het echte bestand, een nagebootste drive met
  afwijkende waarden, een alleen-lezen object, een object dat niet bestaat, een geweigerde waarde, een waarde die niet
  blijft staan; laden, nog eens laden, vergelijken, verkeerde productcode, JSON, onbekend bestand). **Niet getest op
  de echte ISMC**: of alle objecten via EtherCAT (SDO) te schrijven zijn zoals via USB, de lengtes, en of 0x2602 = 1
  echt opslaat. Agent 1.27.0 is gebouwd (18-11-2026, `MdeAgent\uitvoer\MdeAgent-setup-1.27.0.exe`); publiceren doet de gebruiker.

## Testrecepten op CoE-drives en "bit" (agent 1.26.0, 18-11-2026)

Wens gebruiker: testrecept voor de nieuwe ISMC-drive (Mosrac "Diamond EtherCAT Drive", productcode 0x00009252, vendor
0x00418108 volgens de ESI-kop; 0x1018:1 heeft in het ESI een andere standaardwaarde) met ingangen monitoren en uitgangen
schakelen. Bronnen: ESI `OMR-DI-TP EtherCAT配置文件.xml` (Downloads gebruiker) en de Mosrac-handleidingen in
`Z:\Projects\MDE\223159 Multipede\40. Software\Servo\Drive docs\Mosrac\` (tekst en plaatjes met pypdf in een venv in de
scratchpad; poppler ontbreekt, dus Read op een PDF werkt niet). Feiten: **0x60FD** bit 0..5 = DI0..DI5, bit 6 = Z-puls;
**0x60FE:1** bit 16..19 = DO0..DO3, alleen actief als dezelfde bits in **0x60FE:2** (masker) 1 zijn; DO-functie
**0x2803:1..** (UINT): 0 unconfigure, **1 Remote DO**, 2 Fault, 3 Brake, 4 Goal to reach, 5 SVON, 6 Brake torque in place
(plaatje uit de PC-softwarehandleiding). DI: 0x2702 = effective way (0 invalid, 1 low, 2 high, 3 rising, 4 falling), 0x2703
= functie, 0x2704 = filtertijd. De DO "Effective output" (0 Invalid …) staat niet in het ESI (vermoedelijk 0x2802, niet
bevestigd): schakelen de uitgangen niet, dan daar kijken.
- **Was kapot:** `mde.test` eiste een MDE-slave (vendor 0x10E3) tenzij `eis_mde: false`, en de app stuurde dat niet mee:
  een eRob/ISMC-recept stopte meteen. `ExemplaarWerk.StartRecept` stuurt nu `eis_mde` en `procesdata` = `IsMde(p)`: een
  CoE-drive blijft in PRE-OP met SDO's (geen OP met nullen in de RxPDO). Meekijken stuurt `eis_mde` ook.
- **"bit": n** (agent 1.26.0, `mde._bitnr/_lees_obj/_schrijf_bit/_bits_uit`) bij lees, wacht_tot, monitor-objecten,
  knoppen en schakelaars: lezen = `(waarde >> n) & 1`; een knop/schakelaar leest het object, zet of wist alleen dat bit en
  schrijft terug (type standaard UDINT; niet te lezen = de laatst zelf geschreven waarde). De monitor leest elk object maar
  één keer per meting (zes DI's uit 0x60FD = één SDO). Na het recept (`_werker_test`, finally, ook bij Stop/fout) gaan
  de bits die zo aangezet zijn weer uit; de rest van het object blijft. App: `DriveRecept.BitNamen`/`BitNamenUit` →
  `_mdeBits`, lampje aan/uit (`prod-mde-bit`) in plaats van 0/1; uitleg in `DriveTypen.Bouwstenen`.
- Voorbeeldrecept `MdeAgent/voorbeelden/ismc-recept-io.json`: 0x2803:1..4 = 1 (Remote DO, niet blijvend: geen 0x1010),
  masker 0x60FE:2 = 0x000F0000, monitor DI0..DI5 + 0x60FE:1, bediening met vier schakelaars DO0..DO3 (bit 16..19).
- Getest: droge proef agent (scratchpad `d38toets.py`: bits in monitor/lees/wacht_tot, vier schakelaars die elkaar niet
  raken, na afloop en na Stop uit, 0x60FD één keer per meting) en het recept door `DriveRecept.Controleer`/`BitNamen`
  (scratchpad `d38app`). Agent 1.26.0 gebouwd (installer in `MdeAgent\uitvoer`, niet via publiceer-z.bat op de share
  gezet). **18-11-2026: de gebruiker meldt dat het werkt** op de echte ISMC (recept met Remote DO, lampjes en
  schakelaars); 0x2802 bleek dus niet nodig.

## Controllertypen: tabs, receptenlijst met editor (21-10-2026)

- Rechts twee tabs: **Firmware** en **Testrecepten** (alleen bij SDO-slaves). Uitleg staat achter een **?**-knop
  (popup; bouwstenen als tabel in `DriveTypen.Bouwstenen`, bij een nieuwe bouwsteen daar ook bijwerken).
- Recepten: links een lijst, rechts een editor op een concept (`ReceptConcept`); pas **Opslaan** schrijft naar de database
  (alleen als de JSON klopt, `DriveRecept.Controleer` live onder het vak). Niet-opgeslagen wijzigingen: vraag bij wisselen van
  recept, tab of type. "+ Recept"/"+ Voorbeeld" maken het recept meteen aan en kiezen het.
- **Bouwsteen `autostart`** (`{"stap": "autostart", "seconden": 3}`, alleen op het hoogste niveau): Test PCB start het
  recept zodra het testvenster opent, na een aftelling (max. 60 s) met Annuleren (`ExemplaarWerk.Autostart`). Het is
  een instelling, geen stap: `DriveRecept.StappenVoorAgent` haalt hem eruit voor de agent, `StapNamen` en `Bediening(nr)`
  tellen zonder, dus de nummering klopt met "Stap n/m" van de agent. Geen nieuwe agent nodig.
- Link: `productie/drivetypen?type=<id>&tab=recepten&recept=<id>`. In Producten ▸ Techniek ▸ Posities staat voor
  **Directie** achter het controllertype "✎ bewerken" (`MagControllertypen`, `ControllertypeUrl`).

## Testrecepten: venster, grenzen en bediening/HMI (agent 1.20.0, 21-10-2026)

- **Recept-venster** (Test PCB): de uitvoer staat in het testvenster zelf (`VoerTaakUit` telt `mde.test` nu als test;
  daarvoor ging het log naar het scherm erachter). Groot venster (`prod-test-recept`), bovenin Start/Stop/stand, links de
  stappen met een balk op de lopende stap en ✓/✗ + tekst per stap, rechts een vast log (column-reverse = loopt onderaan
  mee). De stap komt uit de logregels "Stap n/m:" (`ReceptVerloop`; "Stap 2.1/3" binnen herhaal telt niet).
- **Grenzen**: een monitor-object mag `min`/`max` hebben (`DriveRecept.Grenzen`, `GrenzenUit`; ook bij Meekijken). De
  grafiek tekent ze als stippellijn in de kleur van de lijn en neemt ze mee in de schaal; een waarde erbuiten wordt rood.
- **Bouwsteen `bediening`** (HMI): `knoppen` (vaste waarde), `schakelaars` (aan/uit, standaard 1/0, type BOOL) en
  `invoer` (getal met min/max), `seconden` (standaard 3600, max 4 uur). De werker wacht op opdrachten via stdin
  (`{"knop": n}`, `{"schakelaar": n, "aan": b}`, `{"invoer": n, "waarde": w}`, `{"klaar": true}`) en schrijft **alleen
  wat in die stap staat**, met de grenzen (`_stap_bediening`); via de procesdata als het object gemapt is. De live-
  tussenstand krijgt `geschreven` (laatste waarde per element) voor de stand van schakelaars. De app toont het paneel
  zolang de lopende stap een bediening is (`DriveRecept.Bediening(nr)`, alleen het hoogste niveau) en stuurt via
  `POST /jobs/<id>/invoer` (`Bedien`). Een recept met bediening krijgt in de app 4 uur + 15 min volgtijd.
- **Stop netjes**: `coe._draai` geeft invoer en Stop door via stdin (draad `doorgeven`); de mde-werker stopt zelf
  (`_STOP`, `_Gestopt`, uitgangen 0 via `_Procesdata.stop`) en geeft een resultaat met `gestopt`; andere werkers worden
  bij Stop meteen afgebroken, mde na 8 s ook. `mde._duur` rekent de time-out (herhaal × blok, bediening).
- Getest tegen de nagebootste Swivel (scratchpad `nep_bediening.py`: knoppen, schakelaar, invoer binnen/buiten grens,
  onbekende knop, Klaar, Stop); app gebouwd, niet in de browser of op de testrig getest.

## MDE-slaves: versie zonder "v", serienummer in 0x1018:4 (agent 1.19.1, 21-10-2026)

- De Swivel-firmware meldt in 0x100A "v1.0.5"; `coe_versie_gelijk` vond dat niet gelijk aan "1.0.5" ("Laden lijkt niet
  gelukt", product 538). Nu `mde.kale_versie`: identiteit, firmware laden en de vergelijking gebruiken de versie zonder
  "v". Oude attributen met "v1.0.5" (bv. product 596) zijn niet aangepast.
- Serienummer: `mde.eeprom`/`mde.serienummer` zetten het in de SII (EEPROM-woord 0x0E/0x0F). 0x1018:4 is volgens het
  ESI read-only (standaard 0) en wordt door de firmware gevuld; die moet bij het opstarten SII-woord 0x0E/0x0F lezen
  (EEPROM-interface van de ESC, registers 0x0502-0x050F, nadat de master de EEPROM aan de PDI gaf) en in 0x1018:4
  zetten. Dat is werk in de firmware, niet in de agent.
- ESI v1.0.7 heeft productcode 0x0000DA93 (eerder 0x00055955).

## MDE-recepten in OP met procesdata (agent 1.19.0, 20-10-2026)

Aanleiding: Swivel (MPR-PCBA-WJ1), recept "Vacuüm en blaas": schrijven op 0x7020:1/2 lukte, maar de kleppen
schakelden niet (druk bleef 100, max 50). Oorzaak: `mde.test` draaide in PRE-OP met SDO's; 0x7020 (kleppen) en
0x6020 (druk) zijn PDO-objecten en de firmware neemt uitgangen alleen uit de procesdata in OP. Nu
(`mde._Procesdata`, `_PdoDrive`): PDO-toewijzing lezen (0x1C12/0x1C13, `ecat_io._mapping`), `config_map`, SAFE-OP,
een draad met send/receive elke 2 ms (timeBeginPeriod 1), dan OP. Lees/schrijf op een gemapt object gaat via het
in-/uitgangsbeeld (op bitniveau, BOOL = 1 bit), de rest blijft SDO. Na afloop uitgangen 0, 20 cycli, terug naar
PRE-OP. Lukt OP niet (of `"procesdata": false` in de taakparameters), dan zoals vroeger alles via SDO, met een
regel in het log. Alle slaves op de bus gaan mee naar OP (met nullen). Getest met een nagebootste pysoem
(scratchpad nep_swivel.py) en op de testopstelling: kleppen schakelen (20-10-2026). Let op: of pysoem tijdens een trage SDO de GIL loslaat (anders
hapert de cyclus en valt de slave op de watchdog terug naar SAFE-OP; het log noemt de langste cyclus als die
boven 50 ms komt).

## Test PCB: waarschuwing firmware ↔ parameterset (20-10-2026)

Aanleiding: product 246 (MPR-PCBA-RZ), drives met firmware 2.9.0, parametersets v1.0.1 gemaakt voor 2.11.0 →
"276 registers, 17 afwijkingen" en een stroomlus zonder meetdata. `ExemplaarWerk.LaadParameters` vraagt nu eerst
bevestiging als `HuidigeFirmware(p)` (laatste uitlezing, anders attribuut drive:n:firmware, anders de agent) volgens
`VersieGelijk` afwijkt van de firmware van de set ("2.9.0.000" ≠ "2.11.0"; "2.11.0.000" = "2.11.0"). Onbekende
firmware = geen vraag. Geldt voor Ingenia en CoE. Niet in de app getest (zou een echte taak starten).

## Producten: verwijzingen in de historie (20-10-2026)

"Ingebouwd in product #322" / "Uit product #322 gehaald" (geschreven door `SamenstellingKiezer`) worden bij het tonen
"product MPR-1 · 57 (#322)", klikbaar (opent dat exemplaar, `OpenExemplaar` = dezelfde route als `?product=`).
`Producten.razor`: `HistorieTekst` (RenderFragment, regex `product #nr`), namen via `GetLabelGegevensAsync` in
`VulVerwijzingen` (vanuit OnAfterRenderAsync, gecached in `_verwezen`; serienummer zonder de voorloopnullen van het
label). De opgeslagen tekst blijft ongewijzigd, dus ook oude regels worden duidelijker. Historietabel en blok
"Laatste historie". Getest op exemplaar 370 → MPR-1 · 57.

## Welkomstscherm hal (20-10-2026)

Relaties ▸ Onderhoud ▸ **Welkomstscherm hal** (`/relaties/welkomstscherm`, `Components/Pages/Welkomstscherm.razor`) en
de knop "📺 Welkom heten" bij een relatie (opent het scherm met die relatie). Instellen: **Directie of
Budgetverantwoordelijke** (besluit gebruiker; er is geen recht projectmanagement). Tabel `Welkomstbord`
(`Welkomstbord_MariaDB.sql`, door de gebruiker te draaien), `Services/IWelkomRepository.cs` (MySql/Geen; lokaal
`Welkom__Geheugen=true`). Per welkom: datum van/tot, tijd van/tot (leeg = hele dag), relatie, gastheer (ZoekKeuze over
werknemers in dienst), tekst.
- **Tv**: `/hal/<sleutel>` zonder inlog (minimal API in Program.cs, `Services/WelkomSchermService.cs`); sleutel in
  `Welkomstscherm:Sleutel` (minstens 12 tekens, staat in appsettings.json; verkeerde sleutel = 404). Losse HTML, geen
  Blazor: klok, ons logo (`/hal/<sleutel>/eigen-logo`: Welkomstscherm:Logo of het factuurlogo 5254), "Welkom", relatie,
  tekst, gastheer met pasfoto (`/werknemerfoto/{id}`, was al openbaar) of initialen. Haalt elke minuut
  `/hal/<sleutel>/data` op, wisselt bij meerdere tegelijk elke 12 s, laadt elke 6 uur opnieuw. Niemand gepland =
  `Welkomstscherm:StandaardTekst`. Voorbeeld van één welkom: `?voorbeeld=<id>` (knop in het beheerscherm).
- **Logo van de relatie**: het nieuwste plaatje met "logo" in de naam bij de documenten van die relatie in de
  filestore (StoreType 311, wens gebruiker); het beheerscherm kan er een toevoegen (bestandsnaam "logo.<ext>").
- Getest lokaal met de geheugenvariant: aanmaken (Mosa, Peter Moerland, tekst), "nu op tv", tv-pagina op 1920×1080,
  data-JSON leeg en gevuld, verkeerde sleutel 404. Logo uploaden niet getest (schrijft in de echte filestore).

## Bestellingen: werkorder zoeken in het orderformulier (19-10-2026)

Het veld Werkorder op tab Algemeen is een zoekvak (`Components/ZoekKeuze.razor`) in plaats van een lange keuzelijst:
`Veld.Zoekbaar = true` in `BestelVelden`, `VeldRaster` toont dan ZoekKeuze (andere schermen ongewijzigd). Typen filtert op
alle woorden in nummer · project · omschrijving en ook op de klant: de lijst bestaat uit `ZoekbareKeuze` (Extra = klant),
de klant staat klein in de uitklaplijst maar niet in het veld (eerdere wens). Pijltjes/Enter kiezen, Esc of wegklikken =
niets wijzigen, "—" = leegmaken. De lijst blijft: open werkorders met inkoop toegestaan plus de huidige. Getest lokaal met
gesimuleerde invoer ("mosa" → 17 werkorders, "224121 rapid"); niet gekozen (zou opslaan).

## Artikelen ▸ Voorraad/Bestellen en weggehaalde velden (19-10-2026)

- Tabblad **Voorraad/Bestellen** (Access: zelfde tabblad in ArtikelenSubForm), voorlopig alleen (wens gebruiker):
  actuele voorraad (view `@VoorraadActueel`) met Overzicht = alle voorraadmutaties (`IVoorraadRepository.HistorieAsync`,
  plaatsnamen via `ILokatieRepository.BoomAsync`; Access-rapport ArtikelVoorraadMutatiesHistory) en besteld tot nu toe
  (view `@OrderItems_BesteldTotaal`, orderstatus 4-6) met Historie = bestellingen met besteldatum
  (`IArtikelRepository.BestelHistorieAsync`; Access-rapport ArtikelBestelHistorie, hier LEFT JOIN). Let op: in het
  Overzicht tellen ook leveringen op een werkorder mee (projectmateriaal, geen plek); die zitten niet in de actuele
  voorraad, net als in Access. Minimum voorraad, in aanvraag, nalevering, besteladvies en binnengeboekt nog niet.
- Uit het artikelscherm weg (staan bij Maakdelen): materiaal, gewicht, plaatdikte; de waarden blijven bij opslaan
  ongewijzigd. Getest lokaal alleen lezend op artikel 830 (1 op voorraad, 5 besteld, gelijk aan Access).

## Voorraadstand per datum (19-10-2026)

Financiën ▸ Rapporten ▸ **Voorraadstand** (`/financien/voorraadstand`, `Components/Pages/Voorraadstand.razor`), van het
Access-formulier VoorraadStandPerDatum (query en rapport VoorraadStand). `IVoorraadRepository.StandOpDatumAsync`:
som van `VoorraadMutaties.Mutatie` per artikel en status, zonder projectmateriaal (`WerkorderID` leeg), met
`@Artikelen.VastgesteldeKostprijs`. **Verschil met Access**: Access vergeleek `MutatieOp <= datum` (= middernacht,
dus zonder de mutaties van die dag); hier tot en met de gekozen dag. Kaartjes per status, groepen met subtotaal,
zoeken in de lijst, MDE-nummer opent `ArtikelVenster`, artikelen zonder kostprijs grijs. Excel: `Services/XlsxSchrijver.cs`
(OpenXml, getallen als getal, geld als "€ #,##0.00", kopregel vast), herbruikbaar voor andere exports. Getest: totalen
gelijk aan een eigen controlequery (19-10-2026: € 481.778,10), xlsx geopend met Excel. De grijze tegel Voorraadstand
onder Voorraad ▸ Rapporten is blijven staan.

## Werkplek-inlog: vaste gebruikers bovenaan (19-10-2026)

In "Wie ben jij?" (`Components/Layout/WerkplekMedewerker.razor`, ook de vergrendeling) staan bovenaan onder "Vaak op
deze werkplek" de zes mensen die hier het vaakst inlogden, daaronder "Iedereen" (zonder de bovenste). Bij zoeken één
lijst, vaste gebruikers eerst. Geteld na elke geslaagde pincode in de browser van die pc (`localStorage`
"werkplekAanmeldingen", via `mdeOpslag`): dus per werkstation, geen tabel; browsergegevens wissen = telling opnieuw.
Getest lokaal met `Werkplekken__Geheugen` (testwerkplek gekoppeld, Kees Blok pincode 2580).

## Pakbonnen (19-10-2026)

Bestellingen ▸ Verzenden ▸ **Pakbonnen** (`/bestellingen/pakbonnen`, `Components/Pages/Pakbonnen.razor`), overgezet van
het Access-formulier Pakbonnen (PakbonSub, PakbonSub2, PakbonNieuw, rapporten Pakbon/PakbonPlaatjes, Verzendlabel).
Bestaande tabellen `Pakbonnen`, `PakbonItem`, `PakbonStatus`; geen SQL-script nodig. `Services/IPakbonRepository.cs`
(MySql/Geen; lokaal `Pakbon__Geheugen=true`: leest echt, schrijft in het geheugen; let op: een nieuwe contactpersoon
gaat via `IRelatieRepository` wél de database in).
- Links de pakbonnen (niet gewist, nieuwste eerst, zoeken op klant of PS-nummer); Wissen = `Deleted = 1` zoals Access.
- Nieuwe pakbon: klant zoeken, t.a.v. kiezen of nieuwe naam (Access eiste een contactpersoon; nieuwe naam = nieuwe
  rij in Contacts), status 1 (Aanmaken), `sGUID` en `AangemaaktDoorID` zoals Access.
- Regels: + Regel, Uit PO (alle regels aan behalve kostenregels zonder artikelnummer; gewicht uit Artikelen, Remark
  "Uit PO-…"), Uit artikelen (`OfferteArtikelZoeker` met `MetPrijzen=false`, dekt ook maakdelen; aantal 1).
  Getallen: "1,5" en "1.5" allebei anderhalf. Opslaan per veld, met een slot tegen wisselen tijdens opslaan.
- Afdruk (`Services/PakbonPdfService.cs`): zelfde opmaak en Edge-route als de factuur (`FactuurPdfService.Begin/Meta/
  Plaats` zijn daarvoor internal), afzender `Pakbonnen:Afzender` (standaard 5254), regels samengevoegd zoals het
  Access-rapport, referenties = de verschillende InkooporderKlant, kolom kg alleen als er gewicht is, "Melding op bon"
  onderaan. Met afbeeldingen: artikelfoto via `LabelService.ArtikelFotoAsync`. Verzendlabel: A5 liggend.
- **Nog niet**: het Dymo-verzendlabel. Access printte op "DYMO LabelWriter DUO Label", lade 1, labeltype 1933088
  (lokale Access-tabel Settings), met LargeShipping.label; dat is een andere printer dan de labelprinter van de app.
- Getest lokaal: lijst, openen, drie PDF's (PS-1705, met foto's), nieuw, regels, uit PO, uit artikelen, status, wissen
  (in het geheugen).

## Financiën afgeschermd (19-10-2026)

Besluit gebruiker: Financiën (menu en schermen) is **volledig** dicht voor wie geen Financial of Directie heeft, ook de AI
(`/ai`, de ✨-knop) en Banktransacties (de rechten per rekening gelden daarbinnen nog). Eén plek:
`HuidigeGebruiker.MagFinancien` en `IsFinancienPad` (`/financien/...`, `/module/financien`, `/ai`). `MainLayout` toont
dan "Geen toegang" in plaats van de pagina (zolang de gebruiker laadt "Laden…", zodat de pagina niet al data ophaalt),
de module staat niet in het menu (ook niet door tegels zonder recht) en niet in het zoekvenster. Directie ziet in de
module ook de tegels met recht Financial (`Module.razor`). Een nieuw financieel scherm: adres onder `/financien/`, dan
valt het vanzelf onder het slot. Getest lokaal: zonder recht dicht (liquiditeit, ai, module), met tijdelijk recht open.

## Factuurinbox: invoice@ en bonnetjes van de telefoon (19-10-2026)

Besluiten gebruiker: bonnetjes zijn betaald met de **zakelijke pas** (geen declaratie), werkorder **niet verplicht**
(de beoordelaar mag hem toevoegen), inbox zien en verwerken = **Financial of Directie** (zelfde als facturen invoeren),
een mail zonder factuur komt ook in de inbox ("Geen factuur gevonden").
- Tabellen `FactuurInbox` + `FactuurInboxBestand` (`FactuurInbox_MariaDB.sql`, door de gebruiker te draaien),
  `Services/IFactuurInboxRepository.cs` (MySql/Geen/Geheugen; lokaal `FactuurInbox__Geheugen=true`). Wat de AI las
  staat als JSON in `Gelezen` (`InboxGelezen`, want `FactuurUitPdf.Gevonden` heeft geen setter).
- **Bonnetje**: MDE mobiel ▸ tegel Bonnetje (`Components/Pages/MobielBon.razor`, `/mobiel/bon`). Foto via
  `InputFile capture="environment"`, in de browser verkleind met `RequestImageFileAsync` (2000 px), lezen met
  `FactuurLezer` op de achtergrond terwijl de collega soort/werkorder kiest; Versturen wacht op het lezen.
  Werkorders: recent door jou (uren, alleen `InkoopToegestaan`) of zoeken (`ZoekInkoopWerkordersAsync`).
- **Beoordelen**: Inkomende facturen ▸ knop "📥 Te beoordelen (n)" (blok boven de filters, opent vanzelf als er iets
  ligt). Beoordelen = `FactuurVenster` met `UitInbox`: bestanden, gelezen velden, kopje met herkomst; bij een bon
  Betaald aan en termijn 0 (niet nog eens via SEPA) en de werkorder als wachtende koppeling (nieuwe PO, bedrag volgt
  ex btw via `WachtKoppeling.Volgt`). Opslaan = gewone factuur, inbox-regel Status 1 (`FactuurToegevoegd`); Negeren = 2.
- **invoice@**: `Services/FactuurInboxOphaler.cs` (BackgroundService, sectie `FactuurInbox`: Aan, Postbus, Minuten,
  Vanaf, Label). Gmail-zoekopdracht `in:inbox -label:"EverythingApp/Verwerkt"`, per PDF/foto een regel (logo's onder
  20 kB overgeslagen, overige bijlagen gaan mee met de eerste), daarna het label (`MailService.VoegLabelToeAsync`, maakt
  het label zo nodig aan). Dubbel tegengehouden door label én `MailId` in de tabel; een mail die faalt wordt tot de
  volgende herstart overgeslagen. **MailService is scoped**: de ophaler maakt per ronde een scope (anders start de app
  niet). Niets wordt uit de postbus verwijderd.
- **Nog niet getest tegen de echte postbus**: lokaal is `Google:ServiceAccountJson` leeg (melding getest). Te
  controleren na inschakelen: of invoice@ een echte gebruiker is (geen groep), het label, en de eerste ronde vanaf
  `Vanaf`. Bonnetje en beoordelen getest met een verzonnen tankbon in het geheugen; Opslaan niet aangeklikt.

## Relaties: leverancier uit een screenshot of PDF (19-10-2026)

Relaties ▸ **✨ Uit screenshot** (`Components/RelatieUitScreenshot.razor`, `Services/RelatieLezer.cs`, via
`BedrockClient.LeesBeeldAsync`, dezelfde plak-/kiesroute als het bestelscherm). De AI leest naam, adres, land (Engels,
gekoppeld aan tabel `Country`), telefoon, e-mail, website, KvK, btw, IBAN en BIC; alles is daarna nog te wijzigen.
Aanmaken = `NieuweRelatieAsync` + `UpdateVeldAsync` per veld, Leverancier standaard aan. Waarborgen:
- `IRelatieRepository.MogelijkDezelfdeAsync`: zelfde KvK/btw/IBAN of onderscheidende woorden uit de naam (stoplijst:
  netherlands, express, bv, gmbh, ...). FedEx werd eerst niet gevonden omdat alleen op "Netherlands" werd gezocht.
- Een treffer met `Werkmaatschappij`/`MDEBV` ("EIGEN BV") = gegevens van MDE zelf: veld leeggemaakt met ⚠. De AI nam
  bij FedEx "Uw BTW nummer" over; de opdracht verbiedt dat nu ook.
- IBAN alleen opgeslagen als mod 97 klopt. `Bankgegevens.Ingekort`: te lang voor het land (lengtetabel) en het begin
  klopt wél, dan dat begin met ⚠ (Materialise: KBO-nummer achter de IBAN geplakt).
Getest met de FedEx-factuur (PNG) en Materialise (PDF); Aanmaken niet aangeklikt.

## Facturen uitlezen via Bedrock (19-10-2026)

`Services/FactuurLezer.cs` gebruikt `BedrockClient` zodra Bedrock is ingesteld (anders Ollama als terugval; `Ai:Bron`,
`Ai:Sleutel/Model/Adres` en de directe Anthropic-route zijn vervallen). Drie wegen: digitale PDF = tekst eruit (PdfPig) en
alleen tekst naar het model; **gescande PDF** = de PDF zelf als Converse-`document` met `citations: {enabled: true}`
(zonder citations leest Bedrock alleen de tekstlaag; met citations bekijkt Claude elke pagina als beeld; die werden
voorheen geweigerd); foto = `image`-blok. Grenzen: beeld 3,75 MB, document 4,5 MB. Tekst komt uit `text`-blokken en, met
citations, uit `citationsContent.content[].text`. Getest (Haiku 4.5) op 3 echte inkoopfacturen + een foto en een
beeld-PDF gemaakt van één ervan: 3-4,5 s per factuur (Ollama: minuten). Materialise gelijk aan de administratie; DHL
(scan) gelijk aan pagina 1 (de boekhouding splitste 7,58 als invoer-btw uit pagina 2 af); FedEx las invoerrechten als btw →
huisregel in `Templates/FactuurUitlezen.txt` (invoerrechten/voorschotprovisie zijn geen btw), daarna gelijk aan de
administratie, ook als scan. Testtip: een PDF-pagina naar PNG met `Windows.Data.Pdf` (TFM net8.0-windows10.0.19041.0).
- **Meteen uitlezen** (wens gebruiker): na kiezen/slepen start `Lees` vanzelf, als de factuur nog geen factuurnummer heeft
  (niet bij een bijlage achteraf); bij meerdere bestanden het bestand met factuur/invoice/rekening/bon in de naam.
- **IBAN/BIC aanvullen**: de AI leest ook `bic`. Ontbreekt IBAN of BIC bij de leverancier, dan stelt het venster voor die
  aan te vullen (knop Toevoegen; `IFactuurRepository.VulBankgegevensAanAsync` vult alléén lege velden). IBAN alleen met
  kloppend controlegetal (`Services/Bankgegevens.cs`, mod 97); BIC van de factuur alleen bij dezelfde rekening, anders bij
  een NL-IBAN afgeleid uit de bankcode (tabel van grote NL-banken). Een IBAN met fout controlegetal geeft geen fraudealarm
  meer maar "niet betrouwbaar gelezen" (Materialise: twee rekeningen op de factuur, model las een onjuiste). Getest in de
  browser (rechten tijdelijk lokaal open, testfactuur via een lokale testserver in de file-input): uitlezen start vanzelf,
  voorstel verschijnt bij een leverancier zonder IBAN; op Toevoegen niet geklikt (schrijft in Relations).

## Vragen aan AI, Financiën (19-10-2026)

Besluit gebruiker: AI **alleen via Amazon Bedrock** (EU). Claude mag, maar alleen via Bedrock (gekozen model:
`eu.anthropic.claude-sonnet-5-5`, regio eu-north-1); géén directe Anthropic-API en géén Ollama. De bestaande routes 'ollama'
en 'claude' (api.anthropic.com) in `FactuurLezer`: **stap 1 gedaan (19-10-2026)**, zie hieronder. Stand
19-10-2026: **werkt** met `eu.anthropic.claude-haiku-4-5-20251001-v1:0` (regio eu-north-1, IAM-sleutels). Nodig waren:
IAM-policy (EU-profiel vanuit eu-north-1 + `foundation-model/*` met conditie `bedrock:InferenceProfileArn`; een conditie
`aws:RequestedRegion = eu-north-1` blokkeert, want het EU-profiel voert uit in o.a. eu-west-3), het Anthropic
use-case-formulier, en één keer gebruik in de playground door een beheerder (Marketplace-abonnement). Haiku 4.5 kent **geen
Flex** (400 "service tier is not supported") en geen aanroep zonder inference profile; de terugval naar `default` werkt.
**Eerste echte test**: het model nam de maandbedragen goed over maar rekende het vergelijkingstotaal fout (heel 2025 als
"jan t/m okt"). Daarom: omzet/kosten per maand zonder uitsplitsing geven één regel per maand met kolom **Cumulatief**, een
melding als de laatste maand nog loopt, en de opdracht om bij vergelijkingen beide perioden met even lange datums op te
vragen. Daarna klopte het antwoord (nagerekend). Gebouwd zijn stap 2 en 3:
- **Invoer** (`Components/AiVraagInvoer.razor`) op de pagina Financiën (`Module.razor`, alleen met Financial/Directie) en
  boven aan Financiën ▸ Analyse ▸ **Vragen aan AI** (`/financien/analyse`, `Pages/AiAnalyse.razor`). Keuze **Direct**
  (laag `Bedrock:LaagDirect`, standaard `default`) of **Mag wachten** (laag `Bedrock:LaagWachten`, standaard `flex`;
  alleen uitgevoerd in de daluren `Bedrock:DalurenVan/-Tot` 18:00-07:00 en het weekend). Klaar = melding bij de bel
  (Meldingen, soort `analyse`; `OrderID` is dan het nummer van de vraag, de bel linkt naar de analyse).
- **Tabel `AiVragen`** (`AiVragen_MariaDB.sql`, **door de gebruiker uit te voeren**) = wachtrij én logboek: vraag, status
  (wacht/bezig/klaar/fout/geannuleerd), antwoord (markdown, getoond met Markdig, HTML uit), gebruikte gegevens (JSON),
  model, laag, tokens, kostenschatting (prijzen per miljoen tokens uit appsettings). `IAiVraagRepository` + Geen/Geheugen.
- **`Services/AiAnalyseService.cs`** (BackgroundService): elke minuut of op een seintje; direct eerst, max 3 tegelijk,
  `ClaimAsync` maakt het ophalen veilig; hangt iets > 30 min op 'bezig' dan bij het starten terug naar 'wacht'. Tool-use
  lus (max 8 rondes). Kent het model de laag niet (400 met "tier"), dan opnieuw met `default`. `AiSignaal` ververst open
  schermen.
- **`Services/BedrockClient.cs`**: Converse-API over HTTP, zonder AWS-SDK. Aanmelden met `Bedrock:Sleutel` (Bedrock API-key,
  Bearer; AWS raadt een lange-termijnsleutel af voor productie) of `AccessKey`/`SecretKey` (+`SessionToken`) met eigen
  **SigV4** (`SigV4`, getoetst met de AWS-voorbeelden "signing key" en "get-vanilla"; canoniek pad dubbel gecodeerd, de ':'
  in de model-id wordt %253A). `serviceTier` = `{"type": "flex"}` enz.; zonder geen veld (default).
- **`Services/FinancieleAiTools.cs`**: de opvragingen (liquiditeit_prognose, verkoopfacturen, inkoopfacturen,
  omzet_per_maand, kosten_per_maand, banktransacties, vaste_lasten). Alleen lezen, max 200 regels plus totalen in de
  opmerking, getallen met een punt. Hergebruikt de repositories (geen proforma's; banktransacties alleen van rekeningen
  waar de vraagsteller bij mag). Omzet/kosten per maand zijn eigen queries en tellen **facturen tussen eigen BV's
  standaard niet mee** (`met_intern`): dit jaar 58 van 252 facturen, ± € 638k.
- **Grafieken** (`Components/AiGrafiek.razor`): het model zet een blok ```` ```grafiek {json} ```` in zijn antwoord (type
  staaf/lijn, titel, eenheid, labels, max 4 reeksen; formaat staat in de systeemopdracht). `AiAnalyse.Delen` knipt het
  antwoord in markdown en grafieken; de grafiek is server-side SVG met de eerste vier categoriekleuren uit het dataviz-palet
  (licht/donker), `<title>` per staaf/punt als tooltip en een uitklapbare tabel. Elke waarde wordt vergeleken met de
  opgevraagde gegevens (cellen en bedragen in de opmerking, op een cent): wat er niet letterlijk in staat geeft een
  waarschuwing. SVG-`<text>` staat in een `<g>`: direct in een Razor-codeblok leest Razor het als zijn eigen text-tag. De
  systeemopdracht is een `$$"""`-string (de accolades in het JSON-voorbeeld). Getest met Haiku: 20 staven, alle waarden
  gevonden; donker thema niet bekeken.
- **Niet alleen financieel (19-10-2026, wens gebruiker)**: `Services/AlgemeneAiTools.cs` met projecten_zoeken,
  werkorders_van_project (uren = ALLE jaren, zo genoemd), uren_per_project (standaard per werkorder opgeteld;
  `per_medewerker` alleen als daarnaar gevraagd), uren_per_medewerker (zonder Financial/Directie alleen eigen uren),
  bestellingen, voorraad (`IVoorraadRepository`), producten_overzicht, product_todos en (alleen Financial/Directie)
  nacalculatie_project met budget (`Workorders.Budget`). De pagina staat op `/ai` (✨ in de bovenbalk,
  naast de bel) en `/financien/analyse`; **sinds 19-10-2026 alleen voor Financial of Directie** (zie "Financiën
  afgeschermd"); later komen er andere vraagmogelijkheden voor iedereen. Of de financiële opvragingen meedoen staat per vraag
  in `AiVragen.Financieel` (bepaald bij het stellen: `Ik.Mag("Financial") || Ik.Mag("Directie")`, dus nooit op een werkplek;
  kolom via `ALTER ... ADD COLUMN IF NOT EXISTS` in het script; zonder kolom afgeleid uit de rechten van de werknemer).
  **Lessen uit de tests met Haiku**: het model telt slecht zelf op (2 van 18 werkordertotalen fout) en pakt soms een
  verkeerde kolom (uren alle jaren als "dit jaar"). Daarom: opvragingen geven de totalen op het gevraagde niveau zelf, en
  kolomnamen en beschrijvingen zijn ondubbelzinnig. Daarna klopten uren per werkorder, nacalculatie en producten (nagerekend).
- **Gesprekken / doorvragen (19-10-2026, wens gebruiker)**: onder het gesprek een vak "Doorvragen" (alleen in je eigen
  gesprek, als er niets meer loopt). `AiVragen.GesprekID` = de eerste vraag van het gesprek; `AiVragen.Berichten` = het hele
  gesprek zoals het naar Bedrock ging (inclusief toolUse/toolResult), bewaard na elke beantwoorde beurt. Een vervolgvraag
  begint met de `Berichten` van de laatste beantwoorde beurt (`AiAnalyseService.Voorgeschiedenis`; zonder: de vragen en
  antwoorden als tekst) en voegt de nieuwe vraag toe. Boven 120.000 tekens worden de toolResults van oudere beurten (behalve
  de laatste 6 berichten) vervangen door een notitie (`Inkorten`). De lijst links toont alleen het begin van elk gesprek
  met "+n vervolgvragen"; rechts staat het hele gesprek. Kolommen via `ALTER ... IF NOT EXISTS` in het script; zonder de
  kolommen geeft doorvragen een duidelijke melding. Getest met Haiku: "welke medewerkers ... op de grootste twee
  werkorders?" na de urenvraag koos zelf 223159-11/-10 en klopte (nagerekend), 10k tokens in.
- Lokaal testen: `Bedrock__Nep=true` (geen AWS; eerste ronde vraagt echt de omzet op, dan een vast testantwoord) en
  `AiVragen__Geheugen=true`. Getest met die twee (rechten tijdelijk lokaal opengezet en teruggezet): direct-vraag loopt van
  wachtrij tot antwoord met gegevens, 'Mag wachten' blijft overdag in de wachtrij. **Niet getest tegen echte Bedrock**
  (nog geen sleutel): de vorm van tool use bij het gekozen model, flex-ondersteuning, de SigV4 tegen AWS zelf.

## Todo bij producten (19-10-2026)

Wens: punten die bij een exemplaar nog moeten gebeuren (bv. de print in een robot moet nog worden doorgesoldeerd), en
een overzicht "welke robots moeten nog worden doorgesoldeerd". Tabel `ProductTodo` (`ProductTodo_MariaDB.sql`, **door de
gebruiker uit te voeren**): per punt het exemplaar, `Wat` (kort en herbruikbaar, het overzicht groepeert erop; bij het
invoeren een keuzelijst met eerdere waarden en dezelfde schrijfwijze als een bestaande), `Toelichting`, aangemaakt/gereed
(datum + werknemer). Los van de oude Access-tabel `Todo` (34 todo's per werkorder/activiteit), die blijft ongemoeid.
- `Services/IProductTodoRepository.cs`: `VanExemplaarAsync` (dit exemplaar + alles eronder, recursieve CTE over
  `ParentProductenID`), `OpenPerExemplaarAsync` (open punten per exemplaar van een type, inclusief die van onderdelen),
  `OverzichtAsync` (met het bovenste product, "wortel", plus klant/project/status daarvan), `WatLijstAsync`.
- Producten ▸ exemplaar ▸ tab **Todo** (`Components/ProductTodoTab.razor`): toevoegen (Enter), afvinken, weer open, ✕ met
  "Zeker?" voor iets dat per ongeluk is ingevoerd. Punten van onderdelen staan erbij met een link naar dat onderdeel.
  Toevoegen/gereed/weer open komen in de historie van het exemplaar. Tabtitel "Todo (n)" en een oranje stipje met het
  aantal in de exemplarenlijst.
- Producten ▸ Overzichten ▸ **Todo-overzicht** (`/producten/todo`, `Pages/ProductTodos.razor`): knoppen per Wat met
  aantallen, zoeken, "ook gereed", afvinken, afdrukken (`@media print` verbergt menu en balk; eerste printstijl in de app).
- Queries getest tegen de echte data met nep-punten in plaats van de tabel (kabel in MPR-1 16 → wortel MPR-1 16, klant
  Viscon). Tabel aangemaakt door de gebruiker en op de server getest (19-10-2026): werkt.
- Het oranje bolletje heeft een eigen kolom in de exemplarenlijst (`.todo-kol`, raster 1,4rem) en een klik erop opent dat
  exemplaar op de tab Todo (`TodoStipKlik`, met `@onclick:stopPropagation`).
- Los hiervan (melding collega): een wijziging van het veld Project ververst nu ook de exemplarenlijst (`Bewaar`).
- **Kopiëren** (tab Todo, "Kopiëren naar andere exemplaren…"): open punten kiezen, doel = links aangevinkte exemplaren of
  serienummer van t/m (zelfde type, `_alleProducten`, zonder gewiste). `KopieerAsync` voegt per doel alleen toe wat daar
  nog niet open staat (zelfde Wat + Toelichting), in één transactie; per doel één historieregel "Todo gekopieerd van ...".
  Een punt van een onderdeel komt bij het doel zelf met "bij <type>" in de toelichting (geen koppeling naar het onderdeel
  van het doel).

## Zoekvak + lijst als combobox (19-10-2026)

`wwwroot/zoeklijst.js` (geladen in App.razor), één globale keydown-listener. **Opt-in**: het zoekvak krijgt
`data-zoeklijst`; zijn lijst is de eerstvolgende `.wn-namen` (of `[data-zoeklijst-lijst]`) tot 6 niveaus omhoog.
Automatisch herkennen is geprobeerd maar ving ook scanvelden (Producten "Serienummer of scan", SN-veld in
SamenstellingKiezer) en het formulier Nieuw project; daarom expliciet. **Enter** in het zoekvak: na 500 ms rust in de
lijst (een zoekvak met onchange zoekt pas na de Enter) en precies één `button.wn-naam` → die wordt aangeklikt; niet bij
`data-zoeklijst="pijltjes"` (zoekvakken die ook scannen: Artikelvoorraad, Dragers). **Pijltje omlaag**: naar de eerste
regel; in de lijst pijltjes/Home/End, Enter = de knop zelf, Esc of omhoog op de eerste = terug naar het zoekvak, een
letter of spatie = verder typen. Een lijst met `tabindex` (Bestellingen) houdt zijn eigen pijltjes: alleen de focus
gaat naar de lijst. Focusstijl `.wn-naam:focus-visible`. Nieuw zoekvak met lijst? Zet er `data-zoeklijst` op.
WerkorderVeld en NieuweBestellingVenster hebben hun eigen toetsenbordafhandeling en doen niet mee. Getest op Relaties
(mosa + Enter opent de enige treffer; omron + pijltjes + Enter opent de gekozen).
Producten: bij het openen staat de cursor in "Serienummer of scan" (`_scanVeld.FocusAsync()` bij de eerste render),
zodat je meteen kunt scannen; "Zoek type" heeft `data-zoeklijst` (mpr-1 + Enter opent het type).

## Veld opslaan vs. ander record kiezen (19-10-2026)

Gemeld bij Producten: opmerking typen, zonder het veld te verlaten een ander exemplaar aanklikken, en de opmerking
leek niet opgeslagen. Oorzaak: het `onchange` vuurt bij het verlaten van het veld, vlak voor de klik; Blazor Server
laat een tweede event doorlopen zodra de eerste op een `await` staat. Het nieuwe exemplaar werd dus al geladen
terwijl de UPDATE nog liep, en daarna schreef `Bewaar` de oude waarde in `_velden` van het nieuwe exemplaar.
Fix in Producten, Bestellingen, Projecten, Relaties en Werknemers: `Bewaar` is een wrapper die de taak in
`_opslaanBezig` zet (`BewaarKern` doet het werk met `vanId`, het id van het moment van de wijziging, en raakt
`_velden` alleen aan als dat record nog open staat); `Kies…` doet `await WachtOpOpslaan()` voordat het de velden
van het nieuwe record laadt. Tweede helft (na de test van de gebruiker): heeft het nieuwe record dezelfde waarde
als het oude vóór het typen (bv. allebei leeg), dan ziet Blazor geen verschil en blijft de getypte tekst in het
DOM-veld staan. Daarom `@key` op het veldenblok met het record-id (VeldRaster in Producten/Bestellingen/Projecten,
de `wn-velden`-div in Relaties/Werknemers): bij een ander record worden de velden opnieuw opgebouwd.
Niet in de browser getest (schrijft naar de database); bouwt wel.

## Tarieven berekenen (19-10-2026)

`/financien/tarieven` (Financiën ▸ Tarieven berekenen, recht Financial), `Components/Pages/Tarieven.razor`: het losse
gebruik van Access' InvoiceImportHours. Klant zoeken → project/werkorders/periode (zelfde keuze als het importvenster)
→ Uren tonen (gerekend met `IUrenImportRepository.RekenAsync`, regels in `Services/Tariefregels.cs`) → samenvatting per
werkorder/medewerker/uurtype + de losse urenregels. **Tarieven opslaan** = Access' "Bereken tarieven"
(`SchrijfTarievenAsync`, los van een factuur). **Factuur maken met deze uren** opent `VerkoopFactuurVenster` als nieuwe
factuur via `FactuurVoorstel.Regels` (nieuw: meerdere regels ineens; uren die al op een factuur staan doen niet mee).
Het importeren vanuit een bestaande factuur blijft `UrenImportVenster` (markup grotendeels gelijk; bewust niet samengevoegd).
In beide: na het aan-/uitvinken van een werkorder springt de periode naar de eerste t/m laatste dag met uren in die
keuze (`PeriodeVanUrenAsync`; wens gebruiker, zoals Access' 'zoek data' bij een klik op de werkorder).
Niet overgenomen: de Access-rapporten "Overzicht project" en "Weekoverzicht per klant". Niet getest in de browser
(lokaal geen Financial-recht); bouwt wel.

## Financiën: blok Analyse (19-10-2026)

In `Services/Menu.cs` bij Financiën een groep **Analyse** onder Rapporten, met Liquiditeitsoverzicht (verhuisd uit
Rapporten). Hier zet een collega van de gebruiker zijn tools bij: een `MenuItem` met recht `"Financial"` toevoegen.
De lege knop "Bankgegevens exporteren" (Bank) is weg.

## Recht MagFirmware (22-10-2026)

Firmwareversies toevoegen en wijzigen (Controllertypen > tab Firmware: versie, status, bestanden, vrijgegeven, opmerking,
verwijderen) alleen met de kolom **`Werknemers.MagFirmware`** (`Werknemers_MagFirmware_MariaDB.sql`, zelf draaien; per
werknemer in SQL zetten, besluit gebruiker). Zonder recht: tabel in een `fieldset disabled` (downloadlinks blijven werken)
en een uitleg; de handlers controleren `MagFirmware` ook zelf. Directie krijgt het niet vanzelf. Testrecepten vallen er
niet onder. Lokaal bekeken zonder recht (alles uit, 4 downloadlinks werken).
Ook aan te vinken op het werknemersscherm, tab Rechten ("Mag firmware beheren", `WerknemerVelden`; die tab ziet alleen HRM).
**+ Firmwareversie** (DriveTypen `NieuweFirmware`): de lijst sorteert op versie (nieuwste boven), dus de nieuwe regel
"(versie)" sprong naar boven terwijl de knop onder de tabel staat. Nu blijven de bestaande regels staan en komt de nieuwe
onderaan (`_nieuweFirmware`, geel), met een leeg versieveld en de cursor erin; opnieuw openen sorteert weer op versie.

## Uitgaande factuur: Gmail-handtekening onder de mail (24-10-2026)

Wens collega ("vroeger deed Outlook dat"). Versturen via de Gmail-API zet de Gmail-handtekening er niet onder, dus
`MailService.HandtekeningAsync` leest hem (`settings/sendAs/<adres>` → `signature`, HTML; scope gmail.readonly/modify
volstaat) en `MailService.MetHandtekening` maakt van de platte tekst HTML met de handtekening eronder (dan `html: true`).
`FactuurVersturenVenster`: onder Tekst een vinkje "Mijn Gmail-handtekening eronder" (standaard aan) met voorbeeld; zonder
handtekening in Gmail de uitleg waar je hem instelt. Geen veld in Werknemers nodig (besluit: één plek, Gmail). Niet lokaal
te testen (geen Google-login).
**Ook bij bestellingen en offertes** (zelfde dag, op verzoek): `BestelMailVenster` (offerteaanvraag/bestelling aan de
leverancier) heeft een vinkje Ondertekening "Gmail-handtekening (in plaats van naam en logo)", standaard aan als er een
is; `BestelMail.Html(..., handtekening)` zet hem na "Met vriendelijke groet," in plaats van naam/gegevens/logo (de grijze
adresregel blijft) en het logo gaat dan niet als ingebed plaatje mee. Op een werkplek de handtekening van de alias
(`HandtekeningAsync` vraagt `sendAs/<Afzender>`, "Naam <adres>" wordt het adres). `OfferteVersturenVenster`: vinkje +
voorbeeld zoals de factuur, het concept wordt dan HTML (`MaakConceptAsync(..., html:)`); Gmail zet zelf geen handtekening
onder een concept dat via de API klaarstaat. De handtekening wordt op de achtergrond opgehaald (venster opent meteen).
Niet lokaal getest (geen Google-login).
Link naar de plek in Gmail: `https://mail.google.com/mail/?authuser=<adres>#settings/general` (Algemeen ▸ Handtekening;
authuser opent het goede account), plus ↻ om na het opslaan in Gmail opnieuw op te halen.

## Programmeren: firmwareregel bijgewerkt na "Firmware laden" (24-10-2026)

Wens gebruiker (Everest vervangen: 2.09.0, na de update stond er nog steeds 2.09.0 tot opnieuw uitlezen). De
controletabel bovenaan Programmeren (Node / Type / Firmware / Parameterset, `_controles`) werd alleen bij Automatisch
uitlezen gevuld. Nu `ExemplaarWerk.FirmwareBijgewerkt(positie, versie)` na `drives.firmware`/`mde.firmware` (de door de
agent teruggelezen versie) en na `coe.parameters` (teruggelezen firmware): de regel krijgt opnieuw status en parameterset
via `VulFirmware` (uit `ControleerDrives` gehaald; `DriveControle.TypeId` onthoudt het herkende type), en een nog open
uitlezing (`_drives`) krijgt de nieuwe versie, zodat de waarschuwing "andere firmware" bij Parameters laden niet meer op
de oude versie afgaat. Niet getest met een echte drive (schrijft attribuut en historie).

## Kostprijstarieven: melding bovenin en laatst bekend tarief in de nacalculatie (24-10-2026)

Verbeterverzoek. **Melding** `Components/TariefBalk.razor` (in MainLayout onder de Vault-balk, oranje, alleen Financial en
Directie): werknemers die de laatste 30 dagen uren schreven maar voor vandaag geen periode in `WerknemersTarieven` hebben
(`INacalculatieRepository.ZonderTariefVandaagAsync`, met de einddatum van hun laatste tarief); één opvraging na de eerste
weergave, ✕ = voor vandaag gezien (`mdeOpslag` "tarief-balk-yyyyMMdd"). Tarieven worden in Access bijgehouden, niet in
de app. Op 24-10-2026: Marc de Kock (laatste tarief tot 31-12-2025).
**Nacalculatie**: uren zonder tarief voor die datum (de view `_Nacalc_Uurkosten_Overview` laat ze weg) worden in
`LaadAsync` per dag opgehaald en gerekend met het **laatst bekende tarief** van de werknemer (periode met de laatste
begindatum op of vóór die dag; vóór alle periodes: de eerste), zelfde regels als de view; `NacalcUren.LaatstBekend`,
in de tab Uren "≈" voor de kostprijs, voetnoot in Totaal. Daarmee tellen ook de uren precies op een begindatum mee (de
view eist `> Begindatum`). Alleen werknemers zonder enig tarief blijven "niet meegeteld". Werkt door in de voortgang
(Bepaal zelf) en de AI-opvraging. Getest met 225086-02 (Marc 37,5 uur à 65,00; rechten tijdelijk opengezet en
teruggezet).
**Factureren** (zelfde dag, op verzoek): `Tariefregels.Reken` (uren importeren op een factuur en de pagina Tarieven)
gebruikt zonder kostprijstarief voor die datum ook het laatst bekende tarief (afwijking van Access, waar de regel dan
geen bedrag kreeg, ook niet het verkoopbedrag), met de melding "geen kostprijs voor deze datum voor X: laatst bekende
kostprijs gebruikt". Alleen zonder enig tarief blijft het "geen kostprijs bekend". Getoetst met een los programmaatje
(binnen periode, na de laatste, vóór de eerste, geen tarief); niet in het importvenster bekeken.

## Facturen: nieuwe relatie aanmaken vanuit het factuurvenster (19-11-2026)

Wens gebruiker: "ik scan een bon van Piet Puk en die staat nog niet in de relatietabel: via een pop-up toevoegen, met
ingevuld wat al kan op basis van de bon of factuur". Geen nieuw venster gebouwd maar `RelatieUitScreenshot.razor`
(Relaties ▸ ✨ Uit screenshot) hergebruikt, met vier nieuwe parameters:

- `BronInhoud` + `BronSoort`: een bestand om meteen te lezen; de keuzestap (plakken of bestand kiezen) vervalt dan.
  `Vooraf` (`RelatieUitBeeld`): wat de aanroeper al weet; vult aan wat de AI niet vond (naam, IBAN, BIC, btw-nummer;
  een geldige IBAN gaat voor op een verkeerd gelezen) en is het formulier als er geen bestand is, Bedrock uit staat of
  het lezen mislukt. `Kop`: eigen titel. `OnParametersSet` is `OnParametersSetAsync` geworden (zet `_wasOpen` vóór het
  wachten); het deel na het lezen staat in `ToonFormulier` (land, BIC afleiden, bestaat hij al, is het MDE zelf).
- `FactuurVenster.razor`: knop **+ nieuwe relatie** naast 🔍 zoeken en een link bij "Niets gevonden" (alleen met
  `MagInvoeren`). `NieuweRelatie()` neemt het bestand uit het voorbeeld (`_keuzeLos`, anders het eerste leesbare in
  `_gekozen`) en `Vooraf` uit `_gelezen` (wat de factuurlezer vond) of de zoektekst. `RelatieGekozen` kiest de relatie
  via `KiesLeverancier` (met de aliasvraag als de naam op de factuur afwijkt) en draait `ControleerIban`. Het
  relatievenster staat **buiten** het factuurvenster in de opmaak: dat is verplaatsbaar, en een vast venster binnen
  een verschoven venster komt verkeerd te staan.
- Een al opgeslagen factuur heeft zijn bestanden niet meer in het geheugen: dan opent het formulier met alleen de
  naam, en kun je via "← Ander screenshot" alsnog iets laten lezen.
- Het kost een extra aanroep van Bedrock per nieuwe relatie (de factuurlezer leest geen adres, KvK of contactgegevens).
- **Getest:** het relatievenster met bron en gegevens vooraf, via een tijdelijke patch op de pagina Relaties en een
  verzonnen bon (PNG): opent direct, leest alle velden, neemt de BIC van vooraf over, markeert een verkeerd gelezen
  IBAN, Escape sluit zonder iets aan te maken. **Niet getest:** de knop en de afhandeling in het factuurvenster zelf
  (Financiën is lokaal zonder aanmelding afgeschermd en die afscherming is niet opzijgezet), het echte Aanmaken, en
  het pad zonder bestand.

## Artikelen ▸ Solar-prijzen: onze prijzen naast die van Solar (20-11-2026)

De Solar Procurement API (apiportal.solar.eu) was lang blijven liggen op het client secret; dat staat sinds 20-11-2026 in
`appsettings.json` (sectie `Solar`). Eerste stap op verzoek: een overzicht, **alleen lezen**.

- `Services/SolarKoppeling.cs` (singleton): aanmelden met OAuth2 client credentials bij
  `sgidp.b2clogin.com/.../b2c_1a_client_credentials/oauth2/v2.0/token` (scope `https://sgidp.onmicrosoft.com/
  api.procurement/.default`, token 60 min, onthouden), basis `https://api.solar.eu/procurement/V1`.
  - `Solar:AccountId` mag leeg: `/accounts` geeft het ene account (2110087, MDE Automation BV). Het prijzen-adres wil
    het wel (zonder: 401), anders dan de gebruiker in Postman zag.
  - **Ons nummer is niet het prijsnummer.** In `ArtikelSupplier.ArtikelNummerSupplier` staat het nummer van 7 cijfers;
    bij Solar is dat `electricalNumber` of `hwsNumber` (niet elk artikel heeft beide; alleen hwsNumber vond 425 van
    721 nummers, met electricalNumber eerst blijven er 96 regels zonder prijs over). Prijzen komen alleen op
    `SAPMaterialNumber` (10 cijfers): eerst `GET /catalogs/{CatalogId}/products/{nr}?productIdentifier=…`, dan
    `POST /products/prices?accountId=…` in groepen van 50. De producten worden een dag in het geheugen onthouden.
  - Een prijs komt per `PriceQuantity` eenheden (883 per 100 m): teruggerekend naar één eenheid. Prijs 0 (status 40)
    = geen prijs. 429 en 5xx: tot vier keer opnieuw met wachttijd (een 503 kwam bij het proberen voor).
  - De namen van de identifiers staan niet in de zichtbare documentatie maar in de portal-API:
    `/developer/apis/xapi-procurementservices/operations/get-product` (electricalNumber, hwsNumber, eanNumber,
    sapMaterialNumber). Een catalogus-lijst bestaat niet (404).
- `IArtikelRepository.ArtikelenVanLeverancierAsync(Solar:LeverancierId)`: de 748 regels (747 artikelen; één artikel
  staat twee keer bij Solar, vandaar `@key="r"` in de tabel en niet het artikel-id).
- `Components/Pages/SolarPrijzen.razor` (`/artikelen/solar-prijzen`, menu Artikelen ▸ Onderhoud): knop Prijzen ophalen
  (vier opzoekingen tegelijk, voortgang, Stoppen), daarna filter (verschillen, duurder, goedkoper, onbekend, gelijk,
  alles) en zoeken; grootste verschil bovenaan, hoogstens 400 regels in beeld. Verschil = netto Solar tegenover
  netto bij ons; binnen 1% heet gelijk.
  - **Eenheden:** Solar rekent per eigen eenheid, soms per verpakking (klinknagels per blister van 50), en de API
    zegt dat niet betrouwbaar. `Regel.PerVe` vergelijkt met onze prijs per VE als die dichter bij de Solar-prijs
    ligt dan onze prijs per stuk, en meldt dat ("per VE van 50"). Blijft het verschil groter dan +150% of -60%, dan
    staat er "groot verschil: andere eenheid of verpakking?". Het blijft dus een hulpmiddel om na te kijken, geen
    bron om blind over te nemen.
- **Overnemen en de wekelijkse taak** (besluit gebruiker, zelfde dag: "automatisch, 1x per week in het weekend";
  afgesproken: kleine verschillen tot en met 15% automatisch, grote eerst nakijken, eerst de achterstand met de hand).
  **Script nodig: `SolarPrijzen_MariaDB.sql`** (`SolarArtikelBasis`, `SolarPrijsLog`, `SolarPrijsRuns`); zonder werkt
  alleen het overzicht.
  - `Services/SolarPrijsBeheer.cs`. `SolarVergelijk.Reken(artikel, solar, vasteBasis)` is de enige plek met de
    rekenregels, voor scherm én taak: basis per stuk of per VE (vastgelegd, anders wat het dichtst bij ligt), verschil
    op netto, en wat overnemen oplevert: `PrijsPerVE` = Solar-bruto (per stuk × StuksPerVE, of per VE), `Korting` =
    1 − netto/bruto. `Klein(grens)` = meer dan 1% en hoogstens de grens; `Groot(grens)` = daarboven.
  - `ISolarPrijsRepository.NeemOverAsync`: UPDATE van `ArtikelSupplier` (PrijsPerVE, Korting) en de logregel in één
    transactie; `Door` leeg = de taak. Alleen deze twee kolommen worden geraakt; de kostprijs van het artikel niet.
  - Scherm: filter "Klein verschil, over te nemen" (standaard) en "Groot verschil, na te kijken"; per regel
    **Overnemen** (bij een groot verschil eerst een vraag die zegt wat de nieuwe prijs wordt en hoe de Solar-prijs
    gelezen is) en, als StuksPerVE > 1, een knop **per stuk / per VE** die de basis omzet (vastgelegd in
    `SolarArtikelBasis` bij het overnemen); **Alle kleine verschillen overnemen (n)** met een bevestiging. Overnemen
    mag `Artikelbeheer` of `Directie`. Onderaan het logboek (laatste 100) en de laatste run van de taak.
  - `SolarPrijsWaker` (BackgroundService): alleen met `Solar:AutoBijwerken = true` (**standaard uit**), op
    `Solar:AutoDag` (Saturday) na `Solar:AutoUur` (2), één keer per dag volgens `SolarPrijsRuns` (ook een mislukte
    poging telt, anders probeert hij het elk kwartier). Neemt alleen `Klein(Solar:AutoGrens)` over.
  - Melding: soort `solarprijzen` in `MeldingSoorten`, **standaard uit**; `IMeldingVoorkeurRepository.WieWilAsync`
    geeft wie hem heeft aangezet. Link in de bel naar de pagina.
  - Stand 20-11 (alleen gelezen): 281 klein, 335 groot, 36 gelijk, 96 zonder prijs.
  - **Niet getest:** het overnemen zelf, de knoppen, het logboek en de wekelijkse taak (de tabellen bestaan nog niet
    en er wordt lokaal niet in de echte database geschreven). Wel: bouwen, en het overzicht met de nieuwe indeling.
- **Getest** tegen de echte API en de echte artikelen (alleen lezen): 748 regels in ongeveer een minuut; uitkomst
  20-11: 556 duurder bij Solar, 60 goedkoper, 36 gelijk, 96 zonder prijs. **Niet nagekeken:** of die uitkomsten per
  artikel kloppen (veel verschillen van +50% en meer: oude prijzen bij ons, of toch een eenheid), de laatste
  kolombreedtes, donker thema. **Niet gebouwd:** prijzen overnemen, de knop per artikel, voorraad (`/products/atp`) en
  bestellen (`/orders`).

## Projecten: werkorders meteen bij een nieuw project (19-11-2026)

Wens gebruiker: "bij het aanmaken van een project een lijstje van 5 werkorders; minimaal 1 aangevinkt; omschrijving
verplicht op een aangevinkte; een vinkje Inkoop toegestaan dat het veld van de werkorder instelt".

- `Projecten.razor`, blok Nieuw project: `_nieuwWo` (vijf `NieuweWo`: Aan, Oms, Inkoop). De eerste staat aan, Inkoop
  staat overal aan (dat is ook de standaard van een losse nieuwe werkorder). Een omschrijving typen in een regel die
  uit staat, vinkt hem aan.
- **In een pop-up** (wens gebruiker, zelfde dag; eerst een blok boven de lijst): `.cmdk-overlay.midden` met
  `.factuurvenster.pr-nieuw`, kop met ✕ (Escape via `vensters.js`), `data-ctrl-enter`, geen sluiten bij een klik
  ernaast. Fouten staan in `_nieuwFout` in het venster zelf (`.nieuw-fout`): de gewone melding valt achter de pop-up.
  Valkuil: `.pr-nieuw { width }` alleen verloor het van `.factuurvenster` (staat later in app.css, 96rem breed).
  De cursor gaat na het openen naar de omschrijving (`_focusNieuw`, via `mdeAb.focusEl`).
- **Twee mensen tegelijk** (vraag gebruiker, zelfde dag): het voorgestelde nummer (`VolgendProjectnummerAsync`, bij
  het openen) was voor beiden gelijk en `NieuwProjectAsync` controleerde niets; de index op `Projects.Projectnumber`
  is niet uniek (nagekeken, er waren nog geen dubbele nummers). Nu: `GET_LOCK('mde_projectnummer', 10)` om "nummer nog
  vrij?" en de INSERT heen; bezet = `ProjectnummerBezetException`, en `MaakProject` zet dan het volgende vrije nummer
  in het venster met een regel uitleg (er is dan niets aangemaakt). Dit bestond ook al vóór de pop-up. Werkorders
  nummeren per project en botsen bij een nieuw project dus niet. **Niet getest** (vraagt twee schrijvende sessies op
  de echte database).
- **Geen klant gekozen** (wens gebruiker, zelfde dag: "dan graag de melding dat dat zo is"): na de andere controles
  vraagt `MaakProject` met `mdeBevestig` (knoppen "Aanmaken zonder klant" / "Terug"). Terug laat de regel "Er is nog
  geen klant gekozen" in het venster staan; een project zonder klant blijft dus mogelijk, maar niet ongemerkt.
- `MaakProject` controleert eerst alles (omschrijving project, minstens één werkorder, omschrijving per aangevinkte;
  het lege veld kleurt rood) en schrijft dan pas: `NieuwProjectAsync`, daarna per regel in volgorde
  `NieuweWerkorderAsync` (nummers lopen dus gelijk op met het lijstje) en, als Inkoop uit staat,
  `UpdateWerkorderVeldAsync(id, "InkoopToegestaan", 0)`. Geen transactie over het geheel: mislukt een werkorder, dan
  bestaat het project al; het formulier sluit dan, het project wordt geopend en de melding zegt hoeveel werkorders er
  wel zijn (zo wordt het project niet per ongeluk nog eens aangemaakt).
- **Getest** in de browser: de vijf regels, en de drie controles (lege omschrijving project, lege omschrijving
  werkorder met rood veld, geen werkorder aangevinkt); Annuleren, niets aangemaakt (1514 projecten voor en na).
  **Niet getest:** het aanmaken zelf (zou een project in de echte database schrijven), dus ook niet of Inkoop
  toegestaan = nee goed in de werkorder komt.

## Meldingen zelf aan of uit zetten: tabblad Meldingen bij Werknemers (19-11-2026)

Wens gebruiker: "de optie om meldingen te krijgen op diverse gebieden, in een aparte tab onder Werknemers; de eerste
is Activity board toewijzing". **Script nodig: `MeldingVoorkeuren_MariaDB.sql`** (tabel `MeldingVoorkeuren`:
WerknemerID + Soort als sleutel, Aan). Zolang die ontbreekt krijgt iedereen alle meldingen en is het tabblad
alleen-lezen met een regel uitleg.

- `Services/MeldingVoorkeuren.cs`: `MeldingSoorten.Instelbaar` is de lijst van soorten die je zelf kunt uitzetten
  (code = `Meldingen.Soort`, naam, uitleg, standaard). Nu alleen `activiteit` = Activity board toewijzing, standaard
  aan. **Een soort erbij = een regel in die lijst**; het tabblad en de controle bij het versturen volgen vanzelf.
  `IMeldingVoorkeurRepository` (MySql / Geheugen / Geen): alleen wat iemand zelf koos staat in de tabel, de rest volgt
  de standaard. `WilAsync` geeft bij een storing de standaard terug: een fout hier mag geen melding tegenhouden.
- **De controle zit op één plek:** `MySqlMeldingRepository.MaakAsync` vraagt `WilAsync` en maakt de melding niet als
  hij uit staat. De afzenders (Activity board in het scherm en via de API, en alles wat later een melding maakt)
  hoeven er dus niets voor te doen. Een soort die niet in de lijst staat wordt altijd verstuurd.
- `Werknemers.razor`: tabblad "Meldingen" (`TabMeldingen`), alleen op `EigenPagina` (persoonlijke aanmelding, je eigen
  werknemer; ook de basis van het tabblad API-sleutel). Een vinkje per soort, direct bewaard (`ZetMelding`).
- Lokaal proberen zonder tabel: `MeldingVoorkeuren__Geheugen=true`.
- **Getest** met een tijdelijke patch (lokaal is niemand aangemeld) en de keuzes in het geheugen: het tabblad alleen
  op de bedoelde pagina, uitzetten geeft de melding "staat uit" en blijft staan na wisselen van werknemer.
  **Niet getest:** tegen de echte tabel (bestaat nog niet), het pad zonder tabel in de browser, en of een uitgezette
  melding echt niet meer aankomt (dat zou een schrijfactie op de echte Meldingen-tabel vragen).

## Escape sluit het bovenste venster, op één plek geregeld (19-11-2026)

Wens gebruiker: "pop-ups zouden met Escape (direct na openen) gesloten mogen worden; dit is nog niet overal". Oorzaak:
van de ruim honderd vensters in `.cmdk-overlay` ving een deel Escape zelf in Blazor (`@onkeydown`), maar alleen met de
cursor in het venster, en een deel deed er niets mee. Niet per venster opgelost maar met een vangnet:
`wwwroot/vensters.js` (geladen in `App.razor`).

- Escape → 180 ms wachten of iets anders de toets afhandelt: verandert er iets binnen de bovenste `.cmdk-overlay`
  (MutationObserver), is hij weg, of is de focus verplaatst, dan niets doen. Anders de **sluitknop in de kop**
  aanklikken: een `button` met alleen `✕`/`×` (of `✕ Sluiten`), zonder titel of met een titel die met "Sluit" begint,
  hoogstens 90 px onder de bovenkant van het venster. Zo telt een ✕ voor Wissen of een regel weghalen niet mee. Het is
  dus precies een klik op ✕, met dezelfde controles van het venster. Geen sluitknop: `mousedown` + `click` op de
  overlay nadoen (vensters die sluiten bij een klik ernaast). Een uitgeschakelde knop blijft uit.
- Bovenste venster = hoogste z-index, bij gelijk de laatste in het document (`laag2`, `voorbeeld-laag`).
- Cursor in een `select`: alleen `blur()`, de volgende Escape sluit (een open keuzelijst sluit zelf op Escape).
- **Loslaten buiten het venster sluit niet meer** (wens gebruiker, zelfde dag): indrukken in het venster en loslaten
  ernaast geeft van de browser een `click` op de achtergrond (de gezamenlijke ouder), en vensters met
  `@onclick="Sluit"` op de overlay sloten dan. `vensters.js` onthoudt waar de knop werd ingedrukt (`mousedown` op
  `window`, vangfase) en houdt een `click` op `.cmdk-overlay` of `.bevestig-achter` tegen als het indrukken daar niet
  begon (`stopPropagation` in de vangfase, dus vóór Blazor). Het `_overlayDruk`-patroon in een paar vensters is
  daarmee overbodig maar ongemoeid gelaten. Het vangnet voor Escape doet daarom eerst `mousedown` en dan `click`.
  Getest op Nieuwe bestelling: slepen van binnen naar buiten laat het venster staan, een klik ernaast sluit het.
- **Een nieuw venster doet dus vanzelf mee** als het in `.cmdk-overlay` staat en een `✕` in de kop heeft. Wil je dat
  een venster niet met Escape sluit: geen ✕-knop in de kop en geen klik-ernaast.
- Niet via dit vangnet: `mdeBevestig` (eigen Escape, in de capture-fase), het Activity board (`.ab-drawer`,
  `.ab-modal`, `.ab-menu`), `.snel-modal` en het videovenster.
- **Getest** in de browser: Nieuwe bestelling sluit met Escape direct na openen (cursor op de pagina), het zoekpalet
  sluit nog gewoon, en met nagemaakte vensters de acht gevallen (kopknop naast een lagere ✕, alleen "Wissen ✕" +
  klik-ernaast, "✕ Sluiten" met andere titel, eerst iets anders dat dichtklapt, keuzelijst, uitgeschakelde knop, twee
  lagen, geen venster). **Niet getest:** de overige echte vensters een voor een (lokaal zonder aanmelding niet te
  openen), vooral de productie- en testvensters in `ExemplaarWerk`, en een venster waarin voortdurend iets ververst
  (dan slaat Escape die keer over).

## Activity board: API voor Claude Code; bord loopt door (19-11-2026)

- **API** (punt van Gerard: "een API zodat Claude het board extern kan manipuleren"; besluit gebruiker: Claude Code
  binnen het netwerk, geen MCP, geen toegang van buiten). `Services/ActivityBoardApi.cs` (`MapActivityBoardApi`, in
  `Program.cs` vlak voor `MapRazorComponents`), adressen onder `/api/activityboard`. Uitleg voor gebruikers:
  `ActivityBoard-API.md`; skill voor Claude Code: `Skills/mde-activity-board/SKILL.md` (kopiëren naar
  `%USERPROFILE%\.claude\skills\mde-activity-board\`).
  - **Toegang:** geen Google-login. Kop `X-Sleutel` (of `Authorization: Bearer`), config `ActivityBoardApi:Sleutels`
    = lijst van `{ Sleutel, WerknemerId }`. Sleutel korter dan 32 tekens telt niet; geen geldige regels of geen
    database = 404 op alles. Vergelijken op SHA-256 in vaste tijd, 400 ms wachten bij een verkeerde sleutel. De
    werknemer moet `Kiesbaar` zijn (in dienst, persoon), anders 403. Alles staat op naam van die werknemer
    (`GemaaktDoor`, `GewijzigdDoor`); in het logboek komt de naam, nooit de sleutel.
  - **Kan:** `GET /` (wie ben ik, statussen, velden, adressen), `/boards?zoek=`, `/boards/{id}` (`open`, `mijn`,
    `status`, `tekst`), `/mijn?persoon=`, `/zoek?q=` (`open`, `board`, `overal`; hoogstens 100), `/personen`,
    `/activiteiten/{id}`; `POST /boards/{id}/activiteiten` (object of lijst tot 50; eerst alles nalopen, dan pas
    schrijven), `PATCH /activiteiten/{id}` (alleen genoemde velden; lijsten vervangen), `POST
    /boards/{id}/onderwerpen` en `/types` (bestaande naam komt terug met `bestond: true`).
  - **Boards maken en hernoemen** (Gerard liep er dezelfde dag tegenaan; in de app mag iedereen met toegang dat ook):
    `POST /boards` met precies één van `naam` (vrij), `project` (projectnummer), `werkorder` (nummer, exact) of
    `klant` (naam, moet één klant opleveren); `naam` erbij = eigen naam, alleen gezet bij een nieuw board. Opzoeken
    met dezelfde aanroepen als het scherm (`IProjectRepository.ZoekProjectenAsync`, `IUrenRepository.
    ZoekWerkordersAsync`, `IRelatieRepository.ZoekAsync` met alleen klanten). Bestaat het al (ook een vrij board met
    dezelfde naam), dan `bestond: true` en geen tweede: een herhaalde aanroep is dus veilig. `PATCH /boards/{id}`
    met `naam` volgt de regels van `HernoemBoard` in het scherm (standaardnaam = leeg, vrij board houdt een naam).
    Getest met de boards in het geheugen en echte projecten/klanten (alleen gelezen): maken, nog eens maken,
    hernoemen, de foutpaden. Niet getest: een echt werkordernummer en tegen de echte tabel.
  - **Je eigen sleutel zien** (wens gebruiker, zelfde dag: "iedereen zijn eigen key onder Werknemers; men is al
    ingelogd"). `Werknemers.razor`, eigen tabblad "API-sleutel" (`TabSleutel`; eerst een blok onder Basisgegevens, op verzoek
    verplaatst; het tabblad zit alleen in `ZichtbareTabs` op je eigen pagina, en `Kies` gaat terug naar
    Basisgegevens als je vanaf dat tabblad een collega kiest): alleen als `ToonEigenSleutel`
    (`Ik.Ingelogd`, geen werkplek, de gekozen werknemer ben je zelf, en de API staat aan). Ook Directie ziet dus
    alleen de eigen sleutel. `ActivityBoardApi.SleutelVan(config, id)` leest hem uit de instellingen; de waarde komt
    pas in de pagina na Tonen (anders bolletjes), Kopiëren gaat via `mdeKopieer` zonder hem te tonen, en bij een
    andere werknemer kiezen gaat hij weer dicht. Geen sleutel voor jou = een regel "vraag hem aan".
    Het tabblad toont alleen de sleutel: het adres van de app en de alinea met de downloads zijn dezelfde dag op
    verzoek weer weggehaald ("dit mag weg"). De twee adressen hieronder bestaan nog, maar er staat geen link meer
    naar in de app.
    `MapActivityBoardUitleg` (Program.cs, met aanmelding als de login aan staat) geeft
    `/tools/activityboard-api/uitleg` (ActivityBoard-API.md) en `/tools/activityboard-api/skill` (zip met
    `mde-activity-board/SKILL.md`); beide bestanden gaan via de csproj mee naar de publish-map.
    Sleutels voor iedereen in dienst zijn op 19-11-2026 op verzoek in `appsettings.json` gezet (buiten Git); een
    nieuwe collega krijgt er niet vanzelf een (scratchpad-script van die dag, zo opnieuw te maken: werknemers in
    dienst uitlezen, regels toevoegen voor wie er nog geen heeft).
    Getest met een tijdelijke patch en een proefsleutel via een omgevingsvariabele: het blok alleen bij de bedoelde
    werknemer, verborgen/tonen/verbergen, kopiëren met een echte klik, beide downloads. Niet getest: met een echte
    aanmelding (lokaal is niemand aangemeld).
  - **Koppelscript voor PowerShell** (wens gebruiker 20-11-2026, naar zijn eigen `activity-board-skill-auth.ps1`):
    knop op het tabblad API-sleutel zet een script op het klembord dat `MDE_APP` en `MDE_SLEUTEL` als
    omgevingsvariabelen van de Windows-gebruiker zet. **De sleutel staat niet in het script**: geplakte tekst komt in
    de PowerShell-geschiedenis op schijf en het klembord blijft gevuld. `ActivityBoardApi.Koppelscript` maakt een
    eenmalige code (48 hex, 10 minuten, in het geheugen; een nieuwe klik laat de vorige vervallen) en het script wisselt
    die in bij `POST /api/activityboard/koppelen` (kop `X-Koppelcode`, zonder sleutel; 401 bij een verlopen of
    gebruikte code). Elke opdracht staat op één regel, zodat plakken regel voor regel of als blok werkt. Na een
    herstart van de app zijn openstaande codes weg. Getest: zie hieronder bij deze wijziging.
  - **Kan bewust niet:** verwijderen, een bestaand board aan iets anders koppelen, volgorde binnen een vak (slepen).
  - **Dicht tijdens het aftellen naar een nieuwe versie** (wens gebruiker, zelfde dag): zolang `OnderhoudMelding.Huidig`
    gevuld is (vanaf `service-herstarten.bat` of Beheer ▸ Nieuwe versie aankondigen, tot 10 minuten na het tijdstip of
    tot de herstart) geeft `Met` op elk adres 503 met `onderhoud: true`, `opnieuwNaSeconden` en de kop `Retry-After`
    (tot de stop plus een minuut, minstens 60 s). Na de sleutelcontrole, ook voor lezen. Getest in demo-modus:
    aankondigen → 503, intrekken → weer 200.
  - **Zelfde regels als het scherm:** sluitdatum bij een klaar-status en weg bij terugzetten, nieuwe activiteit
    onderaan haar vak (`Baan` = `Lane` van het scherm), melding in de bel voor wie wordt toegewezen (niet aan jezelf),
    en `ActivityBoardLive.Meld` met een eigen bron-Guid zodat elk open board ververst.
  - **Invoer:** status op code of naam, prioriteit op naam of 1-3, personen op id, hele naam, deel van de naam (als
    dat er één oplevert) of "ik"; onderwerpen en types op naam of id **van dat board**. Een onbekend veld is een fout
    (400 met de bekende velden), niet stil overslaan. Fouten als `{ "fout": "…" }` in gewone taal.
  - **Valkuilen (gevonden bij het proberen):** een lambda met alleen `HttpContext` wordt als `RequestDelegate`
    gebonden en gooit het `IResult` weg (lege 200, waarschuwing ASP0016): daarom `Route(...)`. En
    `ReadFromJsonAsync<JsonElement>` neemt ongeldige UTF-8 aan en struikelt pas bij `GetString()` (500): `Body` leest
    de bytes zelf, streng als UTF-8. Windows PowerShell 5 stuurt een tekst-body niet als UTF-8; de uitleg laat
    `[Text.Encoding]::UTF8.GetBytes` zien.
  - `/mijn` en `/zoek` laden elk board in zijn geheel (`LaadAsync`): goed bij tientallen boards, bij honderden hoort
    daar een eigen query.
  - **Getest** (lokaal, demo-modus zonder database, board in het geheugen, een testsleutel via omgevingsvariabelen;
    curl en Windows PowerShell): alle adressen, de foutpaden (geen/verkeerde/te korte sleutel, onbekend veld,
    onbekend onderwerp, naam die bij twee personen past, uit dienst, geen JSON, verkeerde codering, 51 in een keer,
    fout in nummer 2 van een lijst = niets aangemaakt), 45 kaartjes in een keer, é en ö heen en terug, en dat een
    open board in de browser de kaartjes toont zonder verversen. **Niet getest:** tegen de echte database, de melding
    in de bel (in demo-modus is er geen meldingentabel), `Authorization: Bearer`, of de app `appsettings.json`
    opnieuw inleest na het toevoegen van een sleutel, en de skill in een echte Claude Code-sessie.
  - **Nog open (feedback Gerard, zelfde dag):** hij beschrijft het model uit Notion: statussen per board met eigen
    namen, labelgroepen per board (Team, Type, Probleem …), versie, bijlagen en opmerkingen per kaartje, en een
    eenmalige migratie van vier Notion-boards (294 kaartjes). Dat is een wijziging van het board zelf (tabellen en
    scherm), niet van de API, en is **niet gebouwd**: het board heeft acht vaste statussen en twee vaste groepen
    (Onderwerpen, Types). Voor een migratie ontbreekt in de API bovendien het zetten van aanmaak- en sluitdatum en
    van de initiator. Wacht op een besluit van de gebruiker.
- **Kaart openen: icoon, Enter, en meteen na aanmaken** (wens gebruiker, zelfde dag).
  - `button.ab-kopen` in `.ab-ktitel` (float rechts, de titel loopt eromheen; `tabindex="-1"`, want Enter op de kaart
    doet hetzelfde) roept `OpenPaneel(a)`. De sleep- en kiescode in `activityboard.js` slaat knoppen al over.
  - Snel aanmaken in een vak: `SnelOpslaan(open)`. Enter en Klaar openen daarna de pop-up (`OpenPaneel` +
    `_openNieuw = true`, zodat `Verlaten` meldt als de kaart met de filters niet te zien is); een klik ernaast
    (`SnelBlur`) bewaart alleen. "+ Activiteit" opende de pop-up al.
  - Enter: na een klik heeft de kaart de focus en opent `KaartToets` hem (dat werkte al). Nieuw is een vangnet in
    `activityboard.js`: Enter met een gekozen kaart (`.gekozen`) terwijl de focus elders staat (body na het sluiten
    van de pop-up of na verversen) roept `KaartDubbel`. Niet in een invoerveld, op een knop of met pop-up/menu open.
  - **Getest** in de browser: alle drie. **Niet getest:** de tabellen (regels hebben geen icoon), aanraakscherm,
    donker thema.
- **Pop-up: kaartnummer en groter** (20-11-2026; punt van Gerard en wens gebruiker): het nummer staat in de kopregel
  ("Activiteit #61 · board") en als regel Kaartnummer met een zin uitleg. `.ab-drawer` is 1320 px breed (was 1000) en
  mag 95vh hoog; `.ab-sectie textarea` heeft `field-sizing: content` (groeit mee met de tekst, tot 45vh) en een
  minimum van 76 px. Bekeken op 1600x900 met tien regels tekst: het vak is 204 px hoog zonder eigen schuifbalk; de
  pop-up zelf schuift dan wel (zes tekstvakken passen niet op 900 px hoog).
- **Eigen kaartjes vallen op** (wens gebruiker, zelfde dag): `KaartKlasse` geeft `eigen` als de aangemelde werknemer
  in `Personen` staat; `.ab-kaart.eigen` is een amberkleurige outline (#e09b00, 6 px; eerst 2 px, dat viel niet op), in de tabellen een streep voor de
  regel. Altijd aan, los van de knop Markeren (die blauw markeert en de rest dimt, voor wie bij "Toegewezen aan"
  gekozen is). Alleen toegewezen telt, niet de initiator. **Niet bekeken in de browser** (lokaal is niemand aangemeld).
- **Kaartnummer op de kaart** (wens gebruiker, zelfde dag): `span.ab-knr` met `#` + het id van de activiteit, als
  laatste in `.ab-kmeta` (de rij chips) met `margin-left: auto`: het staat dus rechtsonder, en past het niet meer op
  de laatste regel chips, dan komt het eronder. Eerst naast de chips gezet; dat maakte de chips op een smalle kaart
  een kolom (kaart 251 px hoog in plaats van 208). `.ab-kmeta` is daardoor nooit meer leeg. Het nummer is het id
  waarmee de API een kaart aanwijst (`/activiteiten/{id}`); het loopt over alle boards heen op. Alleen op de kaarten,
  niet in de tabellen of de pop-up. Bekeken met een proefboard (kaart zonder chips, met één en met vijf).
- **De maker mag zijn eigen board wissen** (besluit gebruiker, zelfde dag; Gerard kon zijn proefboards niet opruimen).
  `ActBoard.AangemaaktDoor` (nieuw, uit `ActivityBoards.AangemaaktDoor`; `LaadAsync` leest hem als elfde kolom, de
  geheugenversie onthoudt `door`). `MagWissen` in `ActivityBoard.razor` = Directie, of de aangemelde werknemer is de
  maker. Een board zonder bekende maker blijft alleen voor Directie. Geen script nodig: de kolom bestond al en is bij
  alle 8 boards gevuld (nagekeken 19-11-2026). De bevestigingsvraag is gebleven; via de API kan wissen nog steeds niet.
  Getest in demo-modus met een tijdelijke patch (lokaal is niemand aangemeld): eigen board te wissen en na
  bevestigen weg, board van een ander op slot. Niet getest: met een echte aanmelding en tegen de echte tabel.
- **Bord en tabellen lopen door** (wens gebruiker: "nu het board in een venster staat los van de menu's, geen
  verticale scroll op het board zelf"). `app.css` onder `.ab-tabwrap`, alleen `@media screen and (min-width: 900px)`:
  `#ab-wrap` en `.ab-tabwrap` hebben `max-height: none; overflow: visible`. Daardoor plakken `.ab-kolkop`, de `th` van
  de tabellen en `.ab-totaal` aan `main.inhoud` (de kolomkoppen staan direct onder de bovenbalk). Is het bord of de
  tabel breder dan het werkscherm, dan schuift het werkscherm opzij (gezien bij 1000 px breed: de tabel 491 px).
  `activityboard.js`: slepen bij de rand schuift nu binnen de randen van `main.inhoud` in plaats van die van het
  venster. Smaller dan 900 px: het oude eigen schuifvlak. **Getest** met 45 kaartjes op 1500x850: het bord is 2694 px
  hoog zonder eigen schuifbalk, de koppen blijven staan, tabel idem. **Niet getest:** slepen met meeschuiven, de
  totaalregel onder de tabel (was er niet in de proef), donker thema.

## Menu en bovenbalk blijven staan; statusnamen Voorstel en Geaccepteerd (19-11-2026)

- **Alleen het werkscherm schuift** (wens gebruiker: "het menu links en boven altijd in beeld, alleen het werkscherm een
  scrollbar als het nodig is"). `app.css` direct onder `.inhoud { flex: 1; }`, alleen `@media screen and (min-width:
  900px)`: `.shell` is precies `100vh` hoog met `overflow: hidden`, `.sidebar` schuift zelf als het menu te lang is, en
  `main.inhoud` is de schuiver (`overflow: auto`, `min-height: 0`). **Het venster schuift dus niet meer.** Gevolgen:
  - Script dat de pagina wil schuiven, schuift `main.inhoud`: `window.mdeInhoudBoven` (App.razor) en `paginaSchuif` in
    `activityboard.js` (slepen bij de rand). `window.scrollTo`/`scrollBy` doet op een breed scherm niets meer.
  - Blazor zet bij navigeren alleen het venster bovenaan. `MainLayout.LocatieGewijzigd` onthoudt daarom het pad (zonder
    query) en roept na het renderen `mdeInhoudBoven` aan als het pad veranderd is; alleen een andere query (bv.
    `?kaart=`) laat de stand staan.
  - `position: sticky` binnen een pagina plakt nu aan `main.inhoud`; `calc(100vh - …)`-hoogtes op pagina's rekenen nog
    met het hele venster en zijn niet aangepast.
  - Smaller dan 900px en bij afdrukken is alles zoals het was (de print-regels zetten `.shell` al op `height: auto`).
  - **Getest** (lokaal, 1500x850 en 1600x900): Nieuw, Activity board, Bestellingen, Planning: venster schuift niet,
    balk en menu blijven staan, het werkscherm schuift en begint na een menuklik bovenaan; 800px breed = oud gedrag.
    **Niet getest:** kiosk-modus, afdrukken, slepen met meeschuiven op het board, een menu dat langer is dan het scherm,
    de pagina's met een eigen `100vh`-hoogte (Producten, 3D-viewer, Agenda, Mail) op dubbele schuifbalken, donker thema.
- **Verbeterverzoeken: filter per open status** (wens gebruiker: "ook kunnen selecteren op bezig"): Tonen heeft naast
  Open ook Nieuw, Gepland en Bezig (`Zichtbaar`). Na Toevoegen springt een filter waar een nieuw verzoek niet in valt
  terug naar Open.
- **Voorstel en Geaccepteerd** (punt van Gerard: "Backlog en Next een beetje vaag; in Notion Voorgestelde en
  geaccepteerde ideeën"): alleen de naam in `ActStatus.Alle`. De codes `backlog` en `next` (database, CSS-klassen
  `ab-st-backlog`/`ab-st-next`, `ActStatus.Backlog`/`Next` in code) zijn ongewijzigd; geen script nodig.

## Activity board: melding in de bel bij toewijzen (19-11-2026)

Punt van Gerard: "melding als iemand anders een kaartje voor je heeft aangemaakt". `MeldToewijzing(a, personen, nieuw)`
in ActivityBoard.razor: per toegewezen persoon (kiesbaar, niet jezelf) een regel in `Meldingen`, **soort `activiteit`**,
OrderID = de activiteit, tekst "X heeft een activiteit voor je aangemaakt: ‘…’ (Activity board …)" of "X heeft je
toegewezen aan ‘…’". Aangeroepen bij: een persoon toevoegen in de pop-up (`Wissel`), een nieuwe activiteit die al
personen heeft (pop-up bij de eerste titel, snel aanmaken met het persoonsfilter, Dupliceren). Niet bij jezelf
toewijzen, niet bij terugzetten na verwijderen, en **alleen als de afzender een werknemer is** (`Ik.WerknemerId`; op
een gedeelde werkplek of lokaal zonder aanmelding dus geen meldingen; zo schrijft een lokale test met
`ActivityBoard__Geheugen=true` ook niets in de echte tabel Meldingen).
- `MeldingBel`: soort `activiteit` linkt naar `activityboard?kaart=<id>` (zelfde tabblad, de bel gaat dicht), icoon 📌.
- ActivityBoard: `?kaart=` (`KaartUitUrl`). Zonder board in het adres zoekt `BoardVanActiviteitAsync` het board en gaat
  het scherm door naar `activityboard/<board>?kaart=<id>`; met board opent `OpenKaartUitUrl` de pop-up één keer
  (`_kaartUitUrlGedaan`). Bestaat de activiteit niet meer, dan een melding onderin.
- Gebouwd; **niet getest in de browser** (er is lokaal geen afzender, dus er gaat niets uit) behalve `?kaart=` met een
  bestaande en een onbekende activiteit op een board in het geheugen.

## Ureningave: starttijd voorstellen en standaardpauzes; bericht bij verbeterverzoek (19-11-2026)

- **Starttijd voorstellen** (punt van Arnold): dubbelklik in een **leeg** vak Start (nieuwe regel en bestaande regels)
  -> `UrenService.VoorstelStart(regels van de dag zonder deze)` = de laatste eindtijd, anders `StartVanDeDag` (07:30).
  In een gevuld vak doet dubbelklik niets bijzonders (tekst selecteren). Bij een bestaande regel wordt het meteen bewaard.
- **Standaardpauzes** (`UrenService.StandaardPauzes`: 10:00-10:15, 12:30-13:00, 15:00-15:15; in de mail stond
  "12:30-23:00", gelezen als 13:00): bij het opslaan van een **nieuwe** regel (`Opslaan` -> `MetOfZonderPauzes`) die over
  een pauze loopt, vraagt `mdeBevestig` "Standaard pauzetijden meenemen?" met wat er dan ontstaat. Ja (ook Enter) =
  `SplitsOpPauzes`: per stuk werktijd een regel met dezelfde werkorder, omschrijving, tarief en activiteit; kilometers en
  een vast bedrag alleen op de eerste. Nee (ook Esc) = één regel zoals ingevuld. Niet bij een regel over middernacht,
  niet bij het wijzigen van een bestaande regel, niet bij plakken of Boek 8 uur. De pauzes en 07:30 staan vast in de
  code (geen instelling).
- `mdeBevestig` (App.razor) kent nu `opties.ja` en `opties.nee` voor eigen tekst op de knoppen.
- **Bespreken zet de cursor in het tekstvak** (wens gebruiker): `WisselGesprek` zet `_focusGesprek`, en
  `OnAfterRenderAsync` geeft het tekstvak van dat gesprek (`_vakken[id]`) de focus. Niet bij openen via een link uit de bel.
- **Bericht aan de indiener van een verbeterverzoek** (wens gebruiker): `BerichtAanIndiener` stuurt alleen nog als de
  status **gedaan of afgewezen wordt** (met de reactie erbij). Gepland, bezig en een losse reactie geven geen bericht
  meer. Berichten uit het gesprek onder een verzoek (`BerichtAanBetrokkenen`) en bij intrekken zijn ongewijzigd.
- Getest in demo-modus zonder database: dubbelklik geeft 07:30 op een lege dag en 16:00 na een regel tot 16:00;
  07:30-16:00 wordt met Ja vier regels (2,5 + 2,25 + 2 + 0,75 = 7,5 uur). **Niet getest**: Nee, een bestaande regel, de
  echte database, en het bericht bij een verbeterverzoek (lokaal geen Directie).

## Activity board: bord over de hele breedte, eigenschappen in een pop-up (19-11-2026, eindstand)

Besluit gebruiker na een dag proberen: "altijd over de hele breedte en een popup met properties als ik dubbelklik op een
kaartje of via contextmenu". **Dit vervangt het paneel naast het bord** uit de sectie "paneel naast het bord,
rechtermuismenu, persoon markeren" verderop (rechtermuismenu en markeren daaruit gelden nog).
- **Bord**: `.ab-werk > .page { max-width: none }`, kolommen `repeat(8, minmax(var(--ab-kolb), 1fr))` met `--ab-kolb`
  120px, dus geen horizontale schuifbalk tot ongeveer 1300px vensterbreedte. Er is geen ruimte meer voor een paneel.
- **Openen**: één klik kiest de kaart alleen (`_kaartGekozen`, klasse `gekozen`); **dubbelklik** (`dblclick` in
  activityboard.js -> `KaartDubbel`), **Enter** op de kaart of **Openen** in het rechtermuismenu opent de pop-up. Op een
  aanraakscherm opent een tik meteen (geen dubbelklik daar). Tabelregels: `@onclick` kiest, `@ondblclick` opent. Kaart
  en regel hebben een wolkje "Dubbelklik om te openen · rechtermuisknop voor meer".
- **Pop-up** = dezelfde `.ab-drawer`, nu midden in beeld (max 1000px breed, 92vh hoog) met de scrim eronder. Vanaf 900px
  twee kolommen in `.ab-dbody`: links `.ab-eig`, rechts de zes `.ab-sectie` (`grid-row: 1 / span 6`; verandert het
  aantal tekstvelden, pas dat getal aan). Onder 700px schermvullend. Sluiten: ×, Sluiten, klik op de scrim, of Esc;
  Esc werkt ook als de cursor niet in de pop-up staat (activityboard.js -> `SluitPopup`), want na een keuze uit een
  "+ … toevoegen"-lijst wordt die lijst opnieuw gemaakt en is de focus weg.
- De melding onderin staat met de pop-up open bovenin (`.ab-toast.naast`), zodat hij niet over Verwijderen/Sluiten ligt.
- Vervallen: `--ab-paneelb`, `--ab-top` en `paneelTop` in activityboard.js, de klasse `met-paneel`. `LeegGeklikt` haalt
  nu alleen de keuze van de kaart weg.
- Getest lokaal (board in het geheugen, 1700px): één klik = alleen gekozen, dubbelklik en Openen = pop-up, type en
  onderwerp toevoegen in de pop-up, Esc. **Niet getest**: aanraakscherm, de tabelweergaven, donker thema.

## Activity board: Type en Onderwerpen als keuzelijst in het paneel (19-11-2026)

Punt van Gerard: alle types en onderwerpen als knoppen in het paneel gaf "veel onnodige info". Nu zoals Toegewezen
aan: de gekozen waarden als chip met × (`ab-kies aan ab-k-<kleur> ab-persoon`, onderwerpen met hun prioriteitsnummer) en
een keuzelijst "+ type toevoegen…" / "+ onderwerp toevoegen…" met wat nog niet gekozen is (`KoppelGekozen`, sleutel met
`_persoonKiesVersie` zodat de lijst terugspringt). De uitleg over meerdere onderwerpen staat in het wolkje van het label.
Opslaan loopt nog via `Wissel`.

## Activity board: initiator (19-11-2026)

Punt van Gerard: "initiator toevoegen (altijd de persoon die het kaartje aanmaakt), dan kan de uitvoerende het nog
vragen". De kolom `ActivityBoardActiviteiten.GemaaktDoor` werd al gevuld, dus geen script en bestaande kaarten hebben
hem. `Activiteit.GemaaktDoor` (LaadAsync leest hem mee); `NieuweActiviteitAsync` schrijft `a.GemaaktDoor ?? door`, zodat
terugzetten na verwijderen (Ongedaan maken) de oorspronkelijke initiator houdt; bij Dupliceren is het wie dupliceert.
Niet te wijzigen. Te zien in het paneel (regel Initiator onder Toegewezen aan), als kolom in de drie tabelweergaven en
in de csv. Null (aangemaakt op een gedeelde werkplek) = "onbekend". Lokaal bekeken met het board in het geheugen; daar
is niemand ingelogd, dus alleen "onbekend" gezien; de naam komt uit dezelfde `PersoonHtml` als Toegewezen aan.

## Verbeterverzoeken: plaatjes in het gesprek; Ctrl+Enter = versturen (19-11-2026)

- **Plaatjes bij een bericht in het gesprek** (wens gebruiker: "in berichten een afbeelding toevoegen"; de berichtenbox
  kon het al, dus opgevat als het gesprek onder een verbeterverzoek): filestore **StoreType 343**
  (`VerzoekStatus.StoreTypeBerichtPlaatje`), MasterID = BerichtID; **`VerbeterverzoekBerichten_Plaatjes_MariaDB.sql`
  zelf draaien** (FileStoreType, anders weigert de database het plaatje; het bericht wordt dan wel geplaatst, met een
  melding). `VerzoekBericht.Plaatjes` komt uit een GROUP_CONCAT-subquery in `BerichtenAsync`. Scherm: per open gesprek
  wachtende plaatjes (`_plaatjes[verzoekId]`, hoogstens 3 van 10 MB), plakken met Ctrl+V in het tekstvak
  (`mdeKlembord.koppelPlakken` op elk tekstvak, `@ref="_vakken[id]"`; `_plakDoel` = het vak met de cursor, want de
  terugroep `AfbeeldingGeplakt` zegt niet uit welk vak) of een bestand kiezen. Een bericht met alleen plaatjes krijgt de
  tekst "🖼 plaatje". Iedereen mag ze zien, net als de verzoeken zelf (geen regel in `MagBestand`).
- **Ctrl+Enter** (wens gebruiker): algemeen in `wwwroot/invoerfilter.js`. Een scherm doet mee door het vak met de velden
  en de knop het kenmerk **`data-ctrl-enter`** te geven; Ctrl+Enter in een invoerveld daarbinnen klikt de eerste
  `button.primair` die aan staat, nadat er een `change` op het veld is gegeven (velden met `@bind` bewaren pas bij het
  verlaten). Bewust per vak aangezet en niet overal: op een pagina staan vaak meer primaire knoppen. Nu op: het lampje
  (`.idee-inhoud`), nieuw verbeterverzoek (`.verbeter-nieuw`), bericht schrijven in de bel (`.bel-schrijf`), bestelling
  afkeuren (`.afkeur-venster`) en de nieuwe urenregel (`tr.editing`). Niet op de mailvensters (bestelling, factuur): daar
  is per ongeluk versturen te duur.
- Getest lokaal met `Verbeter__Geheugen=true` en het recht tijdelijk open (weer teruggezet): Ctrl+Enter bij een nieuw
  verzoek, en het plaatjesvak in het gesprek staat er en het plakken is gekoppeld. **Niet getest**: echt een plaatje
  plakken of kiezen en versturen (schrijft in de filestore), en Ctrl+Enter op de andere vier plekken.

## Betalingen klaarzetten: zoeken; lege tariefsoorten (19-11-2026)

- **Zoeken** (verzoek van Michiel): `_zoek` en `Getoond` in `BetalingenKlaarzetten.razor` (elk woord moet voorkomen in
  leverancier, factuurnummer, BV, tenaamstelling, omschrijving, IBAN, BIC, bedrag met en zonder duizendpunt, of de twee
  datums). **De zoektekst telt niet mee in `Gekozen`** (dat blijft `Zichtbaar` = filters Vervalt na en BV, met een
  vinkje): zoeken is om te vinden en aan te vinken, niet om wat al aangevinkt is uit het SEPA-bestand te halen. De voet
  zegt "waarvan n buiten de zoekopdracht" met Zoeken wissen. Met een zoektekst werken Selecteer alles / Niets / Alleen
  volledige regels op `Getoond` en laten ze de rest van de selectie staan; zonder zoektekst zoals het was.
  Valkuilen: `class="melding"` is in deze app een zwevende melding rechtsboven, dus een vaste opmerking hoort er niet
  in; en Razor leest `tekst@if (…)` als een mailadres (de `@if` wordt dan letterlijke tekst en de variabele bestaat niet).
  Lokaal bekeken via een tijdelijk tweede `@page`-adres buiten `/financien` (weer weggehaald); knoppen niet getest
  (zonder recht staan ze uit).
- **Lege regels in de keuzelijst Tarief** (gezien door de gebruiker, ook in Access): tabel `Tariefsoort` had 15 regels
  zonder naam (id 18-32, ontstaan op 17-7, 18-9 en 24-9-2026, telkens een paar tegelijk). Deze app schrijft nergens in
  die tabel, dus het komt van Access (of een handmatige bewerking); geen enkele urenregel verwijst ernaar (alleen 1-5
  zijn in gebruik, de enige verwijzing is `FK_Uren_TariefsoortID`). `GetTariefsoortenAsync` slaat regels zonder naam nu
  over. Opruimen: `Tariefsoort_LegeRegels_MariaDB.sql` (de gebruiker voert het uit); daarin staat ook, uitgezet, een
  CHECK die nieuwe lege regels weigert (dan krijgt Access een foutmelding op het moment dat het gebeurt, en weten we
  welk scherm het doet).

## Ureningave: Boek 8 uur liep vast; lege regel open; plakregel (19-11-2026)

- **Oorzaak van het vastlopen** (punt van Gerard): `MySqlUrenRepository.GetSpecialOrdersAsync` en
  `GetGeneralSettingsAsync` gaven vaste nummers terug (90003 Verlof, 90004 Ziek, 90002 woon-werk), overgenomen uit de
  demo-gegevens. Dat zijn geen `Workorders.Werkbon-id`'s; de INSERT in `Uren` faalde op `FK_Uren_Werkorder` en de
  niet-afgevangen fout legde de pagina plat (Blazor-circuit weg). Gold dus ook voor "Woon-werk km".
- **Nu**: de werkorders komen uit de tabellen van Access: `GeneralSettingsSpecialOrders` (Description = `SpecialOrder.Naam`,
  Order, Remark) en `General_settings.ManagementKilometerOrder` (1270 "KMs management"). `UrenService.BoekVrijeUrenAsync`
  geeft `(Gelukt, Tekst)` en `BoekWoonWerkAsync` een foutmelding of null; beide lopen eerst door `ValideerAsync` (werkorder
  bestaat en is open) en de knoppen in Ureningave vangen ook een onverwachte fout af. De melding na het boeken noemt de
  werkorder.
- **De instellingen in de database waren verouderd** (gezien 19-11-2026): Vrije dag -> 37 en Feestdag -> 36 (beide
  gesloten), Ziek -> 2600 ("Versturen": open, dus die zou verkeerd boeken). In 2026 wordt geboekt op 970 (Vrije dag),
  1402 (Feestdag) en 7007 (Ziekmeldingen 2026). **Script `Ureningave_VrijeUren_MariaDB.sql`** zet ze goed; de gebruiker
  voert het uit, **vóór het publiceren**. Ziek heeft elk jaar een nieuwe werkorder en moet dus jaarlijks bijgewerkt.
- **Lege regel staat al open** (wens gebruiker): `Ververs()` eindigt met `NieuweRegel()`. Een ongewijzigde lege regel telt
  niet als niet-opgeslagen (`Onopgeslagen` vergelijkt met `_nieuwBegin`). Na `Opslaan` gaat de cursor naar de
  omschrijving van de volgende lege regel (`_focusNieuw`, `_nieuwOmschrijving`); bij het laden van de pagina niet.
- **Kopiëren en plakken "leek niet te werken"** (punt van Gerard): het werkte, maar de aanwijzing stond alleen even in
  de melding rechtsboven. Nu een regel `tr.plakregel` in de voet van de tabel zolang er iets gekopieerd is (wat, knop
  "Plak … op <dag>", ✕ = vergeten) en de plakknop bovenin is dan `primair`. Een hele dag kopiëren bestond al
  ("Kopieer dag" zonder aangevinkte regels).
- **Testen zonder database**: een tijdelijke map met alleen een kopie van `wwwroot` als `--contentRoot` (geen
  appsettings.json = demo-modus met `JsonDemoRepository`; die schrijft `demo-data.json` in de content root, dus niet de
  projectmap gebruiken). Zo getest: lege regel open, ⧉ en plakken op een andere dag, Boek 8 uur. **Niet getest**: tegen
  de echte database (schrijft uren), Woon-werk km.

## Activity board: kolom Geannuleerd en keuzelijst; Verbeterverzoeken: intrekken (19-11-2026)

- **Status `geannuleerd`** (wens gebruiker): achtste in `ActStatus.Alle`, groep Klaar (krijgt dus een sluitdatum, staat
  bij Voltooid, telt als klaar), kleur orange. Geen script: `Status` is VARCHAR(20). Wat van het aantal statussen
  afhangt: `.ab-bord` in app.css (`repeat(8, …)` en de min-breedte; staat erbij als commentaar), de celkleur
  `.ab-st-geannuleerd` (licht en donker), de hoogte in de plaatsing van het rechtermuismenu (490px), en
  `KlaarStatussen` in `MySqlActivityBoardRepository` (de tellingen open/klaar van het startscherm; nu afgeleid van
  `ActStatus.Alle` in plaats van uitgeschreven).
- **Keuzelijst bij Board openen of maken en bij Koppelen** (punt van Gerard: "een project kunnen selecteren, nu moet je
  nadenken; in Access zat ook zo'n selectievenster"): zonder zoektekst toont `HaalTreffers` de nieuwste 40 projecten
  (`ZoekProjectenAsync` zonder zoektekst, nummer aflopend) of de nieuwste 40 open werkorders; vanaf twee tekens zoekt
  het zoals voorheen (ook 40, de lijst scrolt: `.ab-treffers` max 21rem). Klant: geen lijst, daar typ je een naam.
  `LaadKeuzelijst` bij het openen van het startscherm, bij wisselen van soort en bij Koppelen. `HeeftBoard` zet "board"
  achter wat al een board heeft (alleen op het startscherm bekend, daar is `_boards` geladen).
- **Verbeterverzoek intrekken** (punt van Gerard): `VerzoekStatus.Ingetrokken` ("ingetrokken", past in VARCHAR(12), geen
  script). `IVerbeterRepository.TrekInAsync(id, door)` = één UPDATE met de voorwaarden erin (van deze werknemer, status
  nieuw/gepland/bezig); false = intussen afgehandeld. Knop Intrekken onder de status (`MagIntrekken`: eigen verzoek en
  open; op een gedeelde werkplek is de indiener niet bekend, dus daar geen knop), bevestiging met `mdeBevestig`, filter
  Ingetrokken, en een melding in de bel voor wie de status of reactie al had gezet. Directie kan de status in de
  keuzelijst weer terugzetten.
- Getest lokaal: de keuzelijst (echte projecten, alleen lezen) en de acht kolommen (board in het geheugen). **Niet
  getest**: intrekken (lokaal niet ingelogd, dus geen eigen verzoeken), slepen naar Geannuleerd, de werkorderlijst.

## Ureningave: alleen cijfers in tijd en uren; Service: uren met twee decimalen (19-11-2026)

Punten van Gerard: "bij tijden kan ik ook tekst invoeren, alleen cijfers? Template?" en "15 minuten staat als 0,3".
- **`wwwroot/invoerfilter.js`** (geladen in App.razor, werkt op elke pagina): `input.tijd` neemt alleen cijfers en één
  dubbele punt aan, hooguit 5 tekens (punt, komma, puntkomma en streepje worden de dubbele punt);
  `input[data-alleen="getal"]` alleen cijfers en één komma. Op het `input`-event (capture), dus ook bij plakken; de
  cursor blijft staan. De tijdvakken van Agenda (ook `class="tijd"`) doen zo vanzelf mee. **Geen invoermasker** (zoals
  "00:00" in Access): dan werkt snel typen (8, 830) niet meer; `UrenService.ParseTijd` maakt er op de server een tijd van.
  Geen `maxlength` op die vakken: de browser kapt geplakte tekst dan af vóór het filter de letters eruit haalt.
- **Ureningave.razor**: `LeesTijd` geeft bij iets wat geen tijd is (99, 1:75) een melding en laat de oude tijd staan
  (vroeger werd de tijd stil leeg, bij een bestaande regel ook in de database); `UrenGewijzigd` idem voor de uren.
  `StartGewijzigd`/`EindGewijzigd`/`UrenGewijzigd` geven nu bool terug; `ZetStart`/`ZetEind`/`ZetUren` bewaren alleen bij
  true. `_startVersie`/`_eindVersie`/`_urenVersie` zijn de `@key` van de vakken: ophogen zet terug wat bewaard is (na
  onleesbare invoer, of als de afronding op een kwartier hetzelfde geeft als er stond). Alleen dan, want opnieuw maken
  kost de focus. Uren en KM hebben `data-alleen="getal"`.
- **Service.razor**: `Uren()` was `#,0.#` (0,25 werd 0,3) en is `#,0.##`. Dat is de kolom Uren naast "Aandeel" in "Wie
  werkte aan dit project", en de urenkolom van de projectenlijst erboven.
- Getest lokaal op een nieuwe, niet opgeslagen regel (letters geweigerd, punt wordt dubbele punt, 99 geeft de melding,
  uren 1,526 wordt 1,5). **Niet getest**: een bestaande regel (die schrijft meteen naar de database), Agenda, en de
  Service-pagina in de browser.

## Activity board: paneel naast het bord, rechtermuismenu, persoon markeren (19-11-2026)

**Het paneel naast het bord is dezelfde dag vervangen door een pop-up; zie "bord over de hele breedte, eigenschappen in
een pop-up" hierboven.** Wat hieronder over de plek en breedte van het paneel staat is geschiedenis; rechtermuismenu,
wisselen (`SchrijfTerug(o)`) en markeren kloppen nog.

Wensen gebruiker: het bewerken van een kaart "altijd in beeld, als een property-kader"; het bord werd inactief en een
andere kaart kiezen sloot eerst het paneel.
- **Paneel naast het bord** (vanaf 1200px breed; smaller = het oude schuifpaneel met scrim). `.ab-werk` om pagina en
  paneel; met een open paneel krijgt de pagina `padding-right` (`.ab-werk.met-paneel > .page`) en staat `.ab-drawer`
  `position: fixed` rechts, breedte `--ab-paneelb` (clamp 400px / 32vw / 540px, op `html`), zonder scrim. Bovenkant =
  `--ab-top`: de onderkant van de kopbalk zolang die in beeld is, anders 0; `activityboard.js` (`paneelTop`, bij
  scroll, resize, koppel en focusEl) houdt hem bij. **Eerst geprobeerd en verworpen:** `position: sticky; height:
  100vh` in een flex-rij: bovenaan de pagina viel de voet (Verwijderen/Sluiten) dan onder het venster, en focus op het
  paneel scrolde de pagina.
- **Breedte, tweede ronde (zelfde dag, wens gebruiker: "de kaartjes zijn het belangrijkst", "smaller is beter")**: het
  paneel is `clamp(320px, 21vw, 380px)` (was 400-540) met kleinere marges en een smallere labelkolom; de pagina van het
  board heeft geen `max-width` meer (`.ab-werk > .page`): de gewone 1900px telde de vrijgehouden ruimte voor het paneel
  mee, waardoor er op een scherm van 2560px een leeg vlak tussen bord en paneel bleef en het bord toch schoof.
  `--ab-kolb` (de kleinste kolombreedte) ging van 216 naar 120px, zodat de acht kolommen de breedte verdelen in plaats
  van een horizontale schuifbalk te geven. Gemeten met het paneel open: 2560px = kolom 237px, 1920px = 157px, 1600px
  = ongeveer 123px, alle zonder schuifbalk; op 1366px met paneel schuift het bord nog wel (zonder paneel past het).
  Een zwevend venster is overwogen en niet gekozen.
- **Wisselen**: `OpenPaneel` vervangt `_open` direct (`_paneelVersie` als `@key` op `.ab-dbody`, zodat de velden opnieuw
  gemaakt worden); dezelfde kaart nog eens = niets doen. Wat in een veld getypt was, is al bewaard (change komt voor de
  klik). **`SchrijfTerug(o)` krijgt de activiteit mee**: tijdens het bewaren kan `_open` al een andere kaart zijn; de
  plek in het vak (`Volgorde`) komt uit de lijst, want slepen kan nu met een open paneel. `Verlaten(o)` geeft de melding
  "toegevoegd, maar niet zichtbaar" ook bij wisselen. Kaart/regel in het paneel: klasse `gekozen` (`KaartKlasse`).
- **Rechtermuismenu** (`_menu`, `OpenMenu` via `@oncontextmenu` + `:preventDefault` op kaart en tabelregel; niet tijdens
  slepen): Openen, Status (7), Prioriteit (aan/uit), Aan mij toewijzen / Mij eraf halen (alleen met een gekoppelde
  werknemer), Dupliceren (kopie met alles, titel + " (kopie)", onderaan hetzelfde vak), Verwijderen (`Verwijder(o)`,
  gedeeld met het paneel, met Ongedaan maken). De acties werken op de activiteit in de lijst; `NaarPaneel` zet status,
  prioriteit en personen ook in het open paneel. Plek met css `min()`/`max()` (geen afmetingen van het venster nodig);
  een onzichtbare `.ab-menuvang` sluit het menu bij een klik ernaast, Esc ook.
- **Persoon markeren**: `_markeer` (mdeOpslag "ab-markeer") maakt van de filter "Toegewezen aan" een markering:
  `Gefilterd` slaat het persoonsfilter dan over, `KaartKlasse` geeft `mijn` (blauwe rand) of `dim` (grijs, bij hover
  weer helder). "Ik (naam)" staat bovenaan de keuzelijst (`IkKiesbaar`); Markeren aanzetten zonder gekozen persoon kiest
  jezelf. Bij markeren neemt snel aanmaken de persoon niet over. De weergave "Mijn activiteiten" bestond al.
- **Paneel dicht zonder gekozen kaart** (wens gebruiker, zelfde dag): `activityboard.js` meldt een klik op een lege
  plek (`LeegGeklikt`): binnen `.page.ab`, niet op `button, input, select, textarea, a, label, [role="button"],
  tr.ab-rij, .ab-snel`, niet op de schuifbalk van `#ab-wrap`/`.ab-tabwrap`, en alleen als er een paneel is. Knoppen,
  filters en weergaven laten het paneel dus staan. `OpenSnel` (+ Nieuwe activiteit in een vak) sluit het ook. In beide
  gevallen gaat de focus niet terug naar de kaart (`_focusKaart = null`). Let op bij testen met coördinaten: het bord
  wordt breder als het paneel sluit, dus alles verschuift. Een lege cel aanklikken raakt de (onzichtbare) knop
  "+ Nieuwe activiteit" en opent dus snel aanmaken; dat was al zo.
- Getest lokaal met `ActivityBoard__Geheugen=true` op 1600px (wisselen, tekst blijft bewaard bij wisselen, menu: status,
  dupliceren, verwijderen; filter en markeren) en op 1000px (scrim en schuifpaneel als voorheen). **Niet getest**: "Ik"
  en "Aan mij toewijzen" (lokaal niet ingelogd), slepen met een open paneel, touch, donker thema van het menu.

## Activity board: benodigde tijd per activiteit (19-11-2026)

Verzoek Edwin: per activiteit invoeren hoeveel tijd nodig is om hem uit te voeren. **Script
`ActivityBoard_Tijd_MariaDB.sql`** (kolom `ActivityBoardActiviteiten.BenodigdeUren` DECIMAL(7,2) NULL; op 19-11-2026
stond de kolom al in de database toen ik het naliep, dus het script is uitgevoerd). Zonder de kolom werkt het board
door (`TijdAanwezigAsync`, alleen 'ja' onthouden; het veld zegt dan welk script nodig is, de tabelkolom valt weg).
- **Bewaard in uren** (`Activiteit.BenodigdeUren`, null = niet ingevuld; 0 = leeg). `ActTijd` (Models/ActivityBoard.cs):
  `Lees` begrijpt "1,5" / "1.5" (uren), "1:30", "1u30", "45m", "2u", "2d" (dag = `UrenPerDag` 8 uur, een aanname), hooguit
  9999 uur; `Tekst` toont "45 min" onder het uur en anders "2,5 u"; `Invoer` = het getal voor het invoervak.
- **Scherm**: veld Benodigde tijd onder Vervaldatum in het detailpaneel (`TijdGewijzigd`, via `ZetVeldAsync(…,
  "BenodigdeUren", …)`); chip ⏱ op de kaart; som per statuskolom (wat zichtbaar is binnen de filters) en per baan
  (alleen wat nog niet klaar is, "… open"); kolom "Tijd nodig" in de drie tabelweergaven met onderaan een regel
  (totaal, nog open, aantal open activiteiten zonder tijd); kolom "Benodigde tijd (uur)" achteraan in de csv.
- Valkuil: de `@key` van het invoervak bevat **niet** het id van de activiteit. Een nieuwe activiteit krijgt zijn id
  pas als de titel bewaard is (bij het verlaten van de titel), en met het id in de sleutel werd het vak op dat moment
  opnieuw gemaakt en verloor het de focus. De sleutel telt alleen op bij het openen van een paneel en als de invoer
  niets verandert (onleesbaar, of "2u" bij 2), zodat er weer staat wat bewaard is.
- Getest lokaal met `ActivityBoard__Geheugen=true` (invoer in alle vormen, foutmelding, kaart, sommen, tabel, donker) en
  `LaadAsync` tegen de echte database met de kolom erin (alleen lezen). **Niet getest**: schrijven naar de echte
  database (nieuwe activiteit met tijd, veld wijzigen) en de csv in Excel.

## Activity board wissen (24-10-2026)

Wens gebruiker: een board kunnen wissen, alleen Directie. Knop **Board wissen…** in de kop van het board (naast Naar
Excel), voor iedereen zichtbaar maar alleen voor Directie te gebruiken (zoals bij todo hernoemen). Bevestiging in de pagina
met het aantal onderwerpen, types en activiteiten ("kan niet ongedaan worden gemaakt"; bij een project-/werkorder-/
klantboard: opnieuw openen begint leeg). `IActivityBoardRepository.VerwijderBoardAsync` = alleen `DELETE FROM
ActivityBoards`; de rest gaat mee via ON DELETE CASCADE (op de echte database gecontroleerd: alle 8 FK's CASCADE).
Bijlagen van onderwerpen (filestore 342) blijven staan, net als bij het wissen van één onderwerp. Open schermen van
collega's krijgen via de live-melding "Dit board is verwijderd." Lokaal getest met `ActivityBoard__Geheugen=true`.

## Subwerkorders in nacalculatie, uren importeren en tarieven (24-10-2026)

Gevolg van de werkorderboom (`Workorders.ParentWerkbonID`, altijd hetzelfde project): wat per project optelt klopte al,
maar per werkorder niet. Gedeelde hulp `Services/WerkorderBoom.cs` (Ordenen diepte-eerst op nummer, Nakomelingen,
MetNakomelingen, Voorouders; bestand tegen kringen). Zonder de kolom blijft alles plat (kolomcheck, alleen 'ja' onthouden).
- **Nacalculatie**: `NacalcWerkorder.OuderId` (LEFT JOIN Workorders op de view). Een gekozen werkorder (ook via
  `?werkorder=`) neemt zijn subwerkorders mee; links ingesprongen, "telt mee via ouder" grijs aangevinkt (`nc-via`). In
  het kostenoverzicht boomvolgorde met ↳ en na de laatste nakomeling een regel **Subtotaal <nummer> incl. n
  subwerkorders** (`SubtotaalNa`, diepste eerst); het eindtotaal blijft de som van de eigen kosten (niets dubbel).
  Lokaal getest met 224101-12 (17 en 18 eronder), rechten tijdelijk opengezet en teruggezet.
- **Uren importeren** (factuur) en **Tarieven**: `WerkorderKeuzeUren.OuderId`, lijst in boomvolgorde en ingesprongen; een
  ouder aan- of uitvinken doet de subwerkorders mee.
- **Teamtarief** (`RekenAsync`): heeft een werknemer op de subwerkorder geen teamtarief (geen regel of alles 0), dan dat
  van de dichtstbijzijnde bovenliggende werkorder, met de melding "subwerkorder zonder eigen teamtarief: tarief van
  <nummer> gebruikt". Doorbelast deel en "materiaalkosten niet meenemen" blijven per werkorder (overal standaard).
  Niet in de browser getest (factuur/rechten); de opvraging van de ouders is los op de database gecontroleerd.

## Producten: filter op werkorder (24-10-2026)

Wens gebruiker. Onder producttype/groep een keuzelijst "Alle werkorders" met alleen werkorders waar exemplaren op staan
(`IProductRepository.ExemplarenPerWerkorderAsync`: per WorkorderID de ProductNameIDs met aantal, niet gewist; labels via
het nieuwe `IUrenRepository.GetWorkordersAsync(ids)`, open en gesloten, nieuwste boven, met het aantal erachter). Gekozen:
de typelijst toont alleen types met exemplaren op die werkorder (`NamenGefilterd`), de exemplarenlijst alleen die
exemplaren (`ProductRegel.WerkorderId`, `OpWerkorder` in `StatusZichtbaar` en de tellingen). Het statusfilter blijft
gelden; vallen alle exemplaren van de werkorder erbuiten (vaak: alles "Product gereed"), dan een melding met de knop
"Alle statussen tonen". Scannen of openen via een link buiten het filter zet het werkorderfilter los. De lijst wordt bij
het openen van de pagina opgehaald en na de groepsbewerking Werkorder opnieuw. Lokaal getest (lezen).
Zelfde dag: het **typeplaatje** heeft een eigen tab "Typeplaatje" (na Samenstelling, alleen bij een exemplaar; stond
onder Algemeen) en **Bouwjaar** staat links uitgelijnd (`ProductVelden`: `Links = true`).

## Producten: exemplarenlijst duidelijk en actueel (24-10-2026)

Verbeterverzoek 36 (collega): "Als er geen product is geselecteerd laat hij wel de lijst van mpedes zien … statussen
niet up to date". Oorzaak: het gekozen type stond weggescrold in de typelijst (leek niets gekozen), en de exemplarenlijst
werd alleen bij het kiezen geladen. Nu: kop "Exemplaren van <type>"; het gekozen type scrolt in beeld (`_naarType`,
`mdeInBeeld` in App.razor); `VerversLijst` (alleen de lijst, het geopende exemplaar krijgt zijn verse regel) via ↻ naast
het statusfilter en elke minuut (`_verversKlok`, Producten is nu IDisposable). Lokaal bekeken met ?product=410.

## Activity board: werkorder, "Onderwerp" in plaats van "Probleem", bijlagen (24-10-2026)

Wensen gebruiker. **Script `ActivityBoard_Werkorder_Bijlagen_MariaDB.sql` zelf draaien** (kolom `ActivityBoards.WerkorderID`
en FileStoreType 342).
- **Board bij een werkorder**: vierde soort naast project, klant en vrij (`ActBoardSoort.Werkorder`, gaat voor project
  in `Van`). Eén board per werkorder; een werkorderboard heeft geen ProjectID. `ZorgVoorWerkorderBoardAsync`,
  `KoppelBoardAsync(…, werkorderId)`, `WerkorderDeelAsync` (nummer = projectnummer-werkbonnummer, omschrijving).
  Zoeken via `IUrenRepository.ZoekWerkordersAsync` (ook gesloten). Knop Werkorder alleen als de kolom er is.
- **"Probleem" heet op het scherm "Onderwerp"** (ook voor verbeterpunten en andere todo's). Alleen zichtbare teksten;
  database, code en de sleutel `"problemen"` (ZetKoppelingenAsync) zijn ongewijzigd.
- **Bijlagen bij een onderwerp**: 📎 in de regel (aantal), uitklapregel `li.ab-prob-bijlagen` (geen `ab-prob`, dus het
  slepen in activityboard.js slaat hem over) met miniaturen/bestandslinks, × (mdeBevestig), bestand kiezen of Ctrl+V
  (mdeKlembord.koppelPlakken; `AfbeeldingGeplakt` in de pagina). Filestore StoreType 342, MasterID = ProbleemID, meteen
  opgeslagen. Raster van `.ab-prob` heeft er een kolom bij.
Lokaal getest met `ActivityBoard__Geheugen=true`: werkorders zoeken (echte database, alleen lezen), werkorderboard
openen, onderwerp toevoegen, bijlagenvak; uploaden niet getest (zou in de echte filestore schrijven).
- **Boom op het startscherm** (wens gebruiker, meer overzicht bij een grote lijst): Boom / Lijst (onthouden per pc,
  `mdeOpslag` "ab-weergave", standaard Boom). Klant ▸ Project ▸ Werkorder ▸ subwerkorder (`Workorders.ParentWerkbonID`,
  één niveau), daarnaast "Zonder klant" en "Vrije boards". `GetBoardsAsync` geeft per board `KlantId/KlantNaam` (klantboard:
  zelf; projectboard: Projects.Customer-id; werkorderboard: klant van zijn project), `HoofdProject*` en `OuderWerkorder*`.
  Tussenniveaus zonder eigen board zijn groeperingen (grijs, met aantal boards en open). Klanten standaard ingeklapt;
  Alles uit-/inklappen; zoekvak filtert en klapt de treffers open; het soortfilter werkt ook in de boom. Valkuilen:
  padding met `InvariantCulture` (anders "1,55rem"), en de klasse `groep` bestaat al globaal (dus `ab-boomgroep`).
  Getest in het geheugen (met nep-hiërarchie in `GeheugenActivityBoardRepository`); de klantjoin tegen de echte boards
  gecontroleerd (225086 → Andela, 225092 → Sojitz).

## PO van klant: PDF erin slepen en met AI uitlezen (24-10-2026)

Wens gebruiker (en verbeterverzoek "uitlezen van de PO voor naam klant en bedragen"). In `POKlantVenster` is het
documentenvak een **insleepvak** (`.po-insleep`: label met een onzichtbare `InputFile` erover, dus slepen of klikken).
De eerste PDF/afbeelding wordt meteen gelezen door `FactuurLezer.LeesPoAsync` (eigen opdracht `PoOpdracht`; zelfde
wegen als facturen via `LeesRuwAsync`: tekstlaag → tekst naar het model, scan → beeld, Bedrock of Ollama). ✨ bij een
document (opgeslagen of nog in de wachtrij) doet het opnieuw. `Vul` zet alleen **lege** velden (klant: precies één
treffer of exact gelijk, anders de zoeklijst met de naam zonder rechtsvorm; contactpersoon op naam; PO-nummer; datum
ook als bij een nieuwe PO nog "vandaag" staat; bedrag ex btw; omschrijving; termijnen als er nog geen zijn) en meldt
verschillen met wat er al staat, plus de opmerkingen van het model. Nooit vanzelf opslaan.
Getest (rechten tijdelijk open, teruggezet, niets opgeslagen) met PO 148 (TDC/Tembo): bestaande PO = verschillen klant en
datum gemeld; nieuwe PO met dezelfde PDF via het bestandsveld = PO-nummer, datum, bedrag en omschrijving ingevuld, klant
"Technical Development Corporation" niet bij de relaties → zoeklijst.

## Projecten: tab Kostenbegroting, voortgang tegen begrote kosten (24-10-2026)

Wens gebruiker: het budget (tab Budget) is het **verkoop**budget; de voortgang moet gemaakte kosten tegen **begrote
kosten** afzetten. Nieuwe tab **Kostenbegroting** (zelfde rechten als de budgettabs), `Components/ProjectKostenbegroting.razor`:
- Regels per kostensoort (Uren / Materiaal / Inkoop / Overig, `KostenSoort`) in tabel `ProjectKostenbegroting`
  (**`ProjectKostenbegroting_MariaDB.sql`, zelf draaien**; zonder: een uitleg). `IProjectBudgetRepository.KostenRegelsAsync`
  (null = geen tabel), `BewaarKostenRegelAsync`, `VerwijderKostenRegelAsync`.
- **Begroot tegenover gemaakt** per soort: gemaakt = `NacalcData` (Uurkosten, Materiaalkosten, Inkoop) van alle
  werkorders; "Overig" kent de nacalculatie niet. Nog over en % verbruikt; uren zonder kostprijstarief genoemd.
- **Marge**: verkoopbudget (som BudgetProject) min begrote kosten.
- **Voortgang** (`Projects.Voortgang*`) verhuisd van de tab Budget naar hier; "Bepaal zelf" = gemaakt / begroot (bron
  "bepaald: gemaakt … van begroot …"). Eerder gezette waarden (tegen het verkoopbudget) blijven staan tot opnieuw bepaald.
Lokaal bekeken met 218183 (nep-begroting in het scherm, rechten tijdelijk open; teruggezet): gemaakt uren 54.930,22,
inkoop 100.845,57, totaal 155.775,79 = zelfde als de nacalculatie.

## Todo-overzicht: een punt overal hernoemen (24-10-2026)

Verzoek collega (Tim Franke). Producten ▸ Todo-overzicht: knop **✎ Punt hernoemen** staat er altijd, klikbaar als je een
punt (Wat) gekozen hebt én projectleider bent van een open project (`IProjectRepository.IsProjectleiderAsync`:
Projects.ProjectResponsible, ProjectStatus 1) of Directie (besluit gebruiker); anders uitgeschakeld met uitleg in de
tooltip. Eerst `WatTellingAsync` (exemplaren, open, gereed) in de bevestiging; bestaat de nieuwe naam al, dan staat erbij
dat ze samengevoegd worden. `HernoemWatAsync` = UPDATE op `Wat`, open én gereed. Getest met `ProductTodo__Geheugen=true`
(knop uit zonder recht; met recht tijdelijk open: samenvoegen naar een bestaande naam); query's gecontroleerd. Op 24-10
waren 18 werknemers projectleider van een open project.
**Gereed melden vraagt bevestiging** (wens gebruiker 24-10-2026), in het todo-overzicht én op de tab Todo van een
exemplaar (`ProductTodoTab`); weer open zetten niet. Bij Annuleren springt het vinkje terug via `_herteken` (@key op het
vinkje: Blazor zet een checkbox anders niet terug, want het model is niet veranderd). Getest in het overzicht (geheugen).

## Scannen: AIM-voorvoegsel van de barcode eraf (24-10-2026)

Melding: bestellen met de telefoon gaf "']C1MDE56262' is geen artikelnummer". `]C1` is de AIM-code van het barcodesoort
(Code 128 als GS1-128, FNC1 voorop) die de lezer meegeeft; geen deel van het nummer. `scan.js` (`meld`, v=10) en
`Scannen.ZoekCode` halen nu `^\][A-Za-z][0-9A-Za-z]` en stuurtekens (FNC1/GS = \x1D) eraf, daarna gaat MDE eraf zoals
voorheen. Getest op de regels (JS en .NET): "]C1MDE56262" -> 56262.

## Videobellen op het intranet (22-10-2026)

Wens gebruiker: camera en microfoon rechtstreeks naar een collega, zonder externe dienst. **WebRTC** tussen de browsers
(`wwwroot/videobellen.js`, `mdeVideo`), zonder STUN/TURN: werkt binnen het eigen netwerk, niet van buiten. Camera en
microfoon alleen op **https** (https://everything.mde-automation.nl), niet via http://172.16.1.13:5010 (de app zegt dat).
- `Services/BelCentrale.cs` (singleton): wie online is (`IBelDeelnemer` per tabblad), overgaan (40 s, daarna
  "Niet opgenomen" + bericht soort `gemist` in de berichtenbox), opnemen (andere tabbladen stoppen met overgaan), ophangen,
  en het doorgeven van offer/answer/ice. In het geheugen: na een herstart van de app is iedereen offline.
- `Components/Layout/Videobellen.razor` in MainLayout (gesprek blijft staan bij doorklikken, niet bij F5): inkomende
  oproep rechtsonder met belgeluid (Opnemen/Weigeren), belvenster met beeld van de ander groot en het eigen beeld klein,
  Dempen, Camera uit, Groter, Ophangen. Geen camera = alleen geluid. Meldt zich pas aan in `OnAfterRenderAsync` (niet het
  voorgerenderde exemplaar); op een werkplek opnieuw bij `MedewerkerGewijzigd`.
- Bellen: berichtenbox ▸ **📹 Bellen** (collega's, online met groen bolletje eerst) en 📹 bij een bericht van een online
  collega; via de scoped `BelVerzoek`.
- **Valkuil (gevonden bij testen)**: bij opnemen `_gesprek` vastleggen vóór `NeemOpAsync`, anders komt het offer van de
  beller binnen terwijl het nog niet als eigen gesprek telt en wordt het weggegooid (verbinding blijft op "verbinden").
- Getest lokaal met twee tabbladen (tijdelijke testingang `?belwn=` en nepbeeld via canvas, teruggezet): verbonden,
  beeld 320x180 over en weer, doorklikken, dempen, ophangen aan beide kanten. Niet getest: twee echte pc's met camera,
  een firewall ertussen, gemiste oproep (zou in de echte database schrijven), Weigeren.

## Berichten: plaatjes meesturen (22-10-2026)

Wens gebruiker. In het schrijfvak van de berichtenbox (`MeldingBel`) plaatjes plakken (Ctrl+V, `mdeKlembord.koppelPlakken`
op het schrijfvak, zoals het lampje) of kiezen; hoogstens 3, 10 MB (`BerichtBijlage`). Na versturen naar de filestore:
**StoreType 341** (`Meldingen_Bijlagen_MariaDB.sql`, zelf draaien: FK naar FileStoreType, anders weigert de database),
MasterID = MeldingID (`StuurBerichtAsync` geeft nu het id terug). `AlleAsync` haalt ze op (GROUP_CONCAT), de lijst toont
ze als miniatuur met link. **Privé**: `BestandUitgeven` (Program.cs) laat soort 341 alleen zien aan de ontvanger of de
afzender (`IMeldingRepository.MagBijlageZienAsync`). Wist de ontvanger het bericht, dan blijft het bestand in de
filestore staan. Gebouwd; query's gecontroleerd tegen de database; niet in de browser (lokaal geen login, dus geen bel).

## Projecten: voortgang per project voor het OHW (22-10-2026)

Wens gebruiker: per project een percentage gereed (aanname, voor het onderhanden werk) met een knop **Bepaal zelf**.
Op de tab **Budget** (dus alleen Directie en Budgetverantwoordelijke), onder het totaal (`ProjectBudget.razor`).
Kolommen `Projects.Voortgang` (0-100, 1 decimaal), `VoortgangOp`, `VoortgangDoor`, `VoortgangBron`
(**`Projects_Voortgang_MariaDB.sql`, zelf draaien**; zonder: een uitleg in plaats van het veld). Alleen de huidige
stand (besluit gebruiker), met wie/wanneer/hoe. **Bepaal zelf** = gemaakte kosten / totaal projectbudget (tab Budget;
besluit gebruiker: het projectbudget, ook al is dat meestal de verkoopwaarde). Kosten = de nacalculatie (inkoop +
materiaal + uren); de rekenregels staan nu in `NacalcData` (`Inkoop`, `Materiaalkosten`, `Uurkosten`, `Totaal`,
`TotaalKosten`), Nacalculatie.razor gebruikt dezelfde. Boven 100% wordt 100% met een melding; uren zonder
kostprijstarief worden genoemd. Lokaal getest met project 218183 (kosten € 155.775,79 van € 248.940 = 62,6%), met
opslaan tijdelijk uitgezet en de rechten tijdelijk open; teruggezet.

## Vragen aan AI: slim zoeken op de naam van klant of leverancier (18-11-2026)

Wens gebruiker: "wat geven we per jaar uit aan VA imaging?" gaf 0 regels (de relatie heet "VA-Imaging"), en het model
concludeerde dat er geen facturen waren. De opvragingen zochten letterlijk `name LIKE '%…%'`.
- **`Services/RelatieNamen.cs`** (singleton; alle namen uit `Relations`, tien minuten onthouden): `ZoekAsync(gevraagd)`
  -> `NaamTreffer` (`Letterlijk`, `Lijkt`, `Suggesties`, `Afgekapt`, `Patronen`, `Titel`, `Noot(soort)`).
  `Zoek(gevraagd, namen)` is puur (los te toetsen), in deze volgorde, en **alleen verder als de vorige stap niets vond**:
  1. letterlijk (de naam bevat de tekst): zoals het was;
  2. zonder spaties, streepjes, leestekens en accenten (`Kaal`): "VA Imaging" = "VA-Imaging", "bolcom" = "bol.com b.v.",
     "Wurth" = "Würth";
  3. de losse woorden in willekeurige volgorde (rechtsvormen bv/nv/gmbh … tellen niet; een woord moet aan het begin van
     een woord in de naam staan, of vanaf 4 tekens ergens in de naam);
  4. een tikfout per woord: een woord dat in geen enkele naam voorkomt wordt het woord uit de namen dat er het meest op
     lijkt (zelfde beginletter, 1 teken anders, vanaf 8 tekens 2; bij gelijke afstand het woord dat het vaakst voorkomt)
     en dan opnieuw stap 1-3. Zo wordt "Omrom" het patroon "omron" (alle Omron-relaties, net als letterlijk);
  5. de hele tekst met een tikfout of aan elkaar ("Kaas winkeltje" = "Kaeswienkeltje"): vergeleken met een even lang
     stuk van de naam dat aan het begin van een woord begint, met dezelfde beginletter;
  6. niets: de vijf namen die het dichtst in de buurt komen als `Suggesties`.
  Hooguit 8 namen (`MaxNamen`); meer = `Afgekapt` en de noot vraagt om een preciezere naam.
- **Waarom zo streng in stap 4 en 5**: de eerste versie schoof een venster over de hele naam; "Omrom" vond toen ook
  "Habicom Rotterdam", "RS components" vond "Conveyor Components" en "Ericsons" een bedrijf met "…ery Cons…" erin.
  Daarom alleen aan het begin van een woord en met dezelfde beginletter.
- **Aangesloten** op alle opvragingen met een naamfilter: `FinancieleAiTools` (verkoopfacturen, inkoopfacturen: per
  patroon een keer `ZoekAsync` van de repository, ontdubbeld op Id; omzet_per_maand, kosten_per_maand:
  `RelatieNamen.Voorwaarde`/`Vul` in de eigen SQL) en `AlgemeneAiTools` (projecten op klant, bestellingen op
  leverancier). De titel zegt `'VA-Imaging' (gevraagd: 'VA Imaging')`; `Noot` komt vooraan in de opmerking, zodat het
  model de gebruikte naam noemt, of bij niets zegt dat de naam niet gevonden is. De systeemopdracht
  (`AiAnalyseService.Systeem`) heeft daar een regel over. Niet aangesloten: uren op medewerker (Werknemers) en de
  vrije zoektekst bij banktransacties, projecten en voorraad.
- Getoetst tegen de echte relatielijst en de echte facturen (scratchpad-console `ainaamtoets`, alleen lezen): "VA
  Imaging" geeft dezelfde 22 facturen / € 96.598,47 als "VA-Imaging"; "Omrom Electronics" 177 facturen; "RS components"
  en "Ericsons" niets (met of zonder suggesties). **Niet getest**: een echte vraag via het model (kost een aanroep).

## Vragen aan AI: privé, delen met de directie, wissen (22-10-2026)

Besluit gebruiker: gesprekken zijn **privé** (alleen de vraagsteller); met het vinkje **Delen met de directie** (kolom
`AiVragen.Openbaar` op de eerste vraag van het gesprek, `AiVragen_Openbaar_MariaDB.sql`, ook achteraan
AiVragen_MariaDB.sql) zien directieleden het ook, alleen lezen. Het oude "Van iedereen" voor Directie is weg; Directie
heeft "Ook gedeelde gesprekken" (standaard aan). `LijstAsync(werknemerId, ookGedeeld, max)`, toegang in
`AiAnalyse.Kies` (eigen, of gedeeld en Directie; ook via ?vraag= uit de bel). Eigen gesprek wissen:
`WisGesprekAsync` (DELETE eerste vraag + vervolgvragen, alleen eigen, niet als er nog iets wacht/loopt), met
`mdeBevestig`. Zonder de kolom: alleen eigen gesprekken, delen geeft een melding. Kolomcontrole onthoudt alleen "ja".
Gebouwd; DELETE gecontroleerd met EXPLAIN; niet in de browser getest (lokaal geen login, en een vraag stellen kost
Bedrock-tokens).

## Lopende taak op de agent zichtbaar en te stoppen (22-10-2026)

Melding gebruiker: uitlezen gaf "NO-GO 0 drive(s) … uitlezen mislukt / Er loopt al een taak." (`/drives` geeft 409 als er een
job loopt; de `StopAchtergeblevenTaak`-route gold alleen voor taken via `VoerTaakUit`). Nu in ExemplaarWerk een paneel
bovenaan (`_lopendeTaak`, inline: `.melding.lopende-taak` is niet zwevend): taak, stand, duur en de laatste 6 logregels,
knoppen Taak stoppen en Vernieuwen. `ZoekLopendeTaak`: `/health` ▸ `bezig` (job-id), dan `/jobs/<id>`; jobs van dit scherm
(`_taakJobId`, `_encJobId`, `_serJobId`) tellen niet. Gezocht bij het openen (`OnAfterRenderAsync`, één keer), bij 409 op
`/drives` (dan geen NO-GO) en bij 409 van de seriële monitor. Stoppen + wachten: `StopEnWacht` (ook gebruikt door
`StopAchtergeblevenTaak`). Werkt met elke agentversie. Getest met een nep-agent op poort 5066
(`Productie__UitleesAgent`); op deze pc draait een echte agent op 5055.

## Ureningave: vragen bij weggaan met een niet-opgeslagen nieuwe regel (22-10-2026)

Bestaande regels slaan zichzelf op bij het wegklikken uit een veld; alleen de nieuwe regel (+ Nieuwe regel) moet met
Opslaan. Ureningave.razor vraagt nu (`mdeBevestig`) als die regel iets anders bevat dan vooringevuld (JSON-vergelijking met
`_nieuwBegin`): via `<NavigationLock>` bij een andere pagina, de browser-vraag bij sluiten/herladen, en `MagWeg()` bij
andere dag/week/werknemer/datum, Me, Plak dag en de boekknoppen. Na "Annuleren" zet `_herteken` (@key) de werknemer- en
datumkeuze terug. Lokaal getest (dag wisselen, zijbalk, annuleren, doorgaan); niets opgeslagen.

## Afgekeurd exemplaar niet inbouwen (22-10-2026)

Melding gebruiker: een afgekeurd halffabricaat kon nog aan een robot gekoppeld worden. Afgekeurd = `ProductStatus`
met StatusShort **FAILED** (id 8, "Product afgekeurd"). `IProductRepository.AfgekeurdTest` (EXISTS-subquery op
`p.ProductStatusID`) zit in alle samenstellingsquery's en vult `SamenstellingRegel.Afgekeurd`.
- `ZoekVrijeExemplarenAsync` biedt afgekeurde niet meer aan (`ookAfgekeurd: true` alleen om de reden te kunnen noemen:
  SN typen in `SamenstellingKiezer` zegt dan "… is afgekeurd").
- `KoppelAsync` weigert zelf ook (InvalidOperationException) als er een ouder komt; de kiezers in SamenstellingKiezer
  en Producten controleren `v.Afgekeurd` vooraf.
- Al gekoppelde afgekeurde delen: rood omrand met chip "afgekeurd" in de samenstelling (`sam-afgekeurd`).
- Automatisch uitlezen van een product: drive op een afgekeurd halffabricaat = "AFGEKEURD" (rood) en NO-GO.
- Bij het bouwen zat er al één in: product 410 (MPR-PCBA-RZ SN 72) in MPR-1 SN 4 (product 86); niet aangepast.

## Verbeterverzoeken ook in de lijst toevoegen (22-10-2026)

Beheer ▸ Verbeterverzoeken heeft **+ Nieuw verzoek** (wens gebruiker): tekstvak met de cursor erin, Toevoegen =
`IVerbeterRepository.IndienenAsync` zoals het lampje, maar zonder pagina en zonder schermafdruk (daarvoor blijft het
lampje). Mag wie het lampje ook mag (`Ik.Ingelogd || Ik.IsWerkplek`). Staat het filter op Gedaan/Afgewezen, dan springt
het naar Open zodat het nieuwe verzoek zichtbaar is. Lokaal getest met `Verbeter__Geheugen=true`.

## Berichtenbox: geluidje; werkplek: minuten per werknemer (22-10-2026)

- **Geluidje bij een nieuw bericht** (`MeldingBel.SpeelBijNieuw`): na elk laden (elke minuut of na een seintje) een
  ongelezen bericht met een id boven het hoogste van het vorige laden = nieuw (niet bij het eerste laden). Afspelen met
  `mdeBerichtGeluid(wn, id)` in App.razor: twee tonen via Web Audio, geen bestand; het hoogste gemelde id per werknemer
  in localStorage, zodat meerdere tabbladen niet allemaal piepen. Aan/uit met 🔊/🔇 in de kop van het berichtenvenster,
  onthouden in de browser per werknemer (`mde-geluid-<id>`, standaard aan; aanzetten speelt een proefje). Een browser
  speelt pas geluid na een eerste klik op de pagina. Goed te keuren bestellingen geven geen geluid.
- **Werkplek, afmelden na inactiviteit**: was vast `Pincode.Duur` (30). Nu per werknemer `Werknemers.WerkplekMinuten`
  (`Werknemers_WerkplekMinuten_MariaDB.sql`, zelf draaien; leeg = 30, max 720), op het werknemersscherm tab Status
  ("Werkplek: minuten tot afmelden"). `IWerkplekRepository.MinutenAsync`, gelezen bij aanmelden en als een ander
  tabblad iemand aanmeldde (`HuidigeGebruiker.WerkplekDuur`).
- **Activiteit telt nu zekerder** (melding gebruiker: "de tijd loopt gewoon door"; WerkplekApparaten 4 kreeg na het
  aanmelden maar één activiteit): werkplek.js (v=2) telt ook muisbewegen; mislukt `Tik` (verbinding even weg), dan
  blijft de activiteit staan voor de volgende minuut; `koppel` geeft een nummer en `los(nummer)` van een ouder exemplaar
  zet een nieuwere koppeling niet meer stil. **Werken in een ander programma (TwinCAT, Inventor) telt niet**: de browser
  ziet dat niet. Kan alleen via de tray van de agent (GetLastInputInfo in de sessie van de gebruiker), niet gebouwd.

## Melding "nieuwere MDE Agent": direct installeren (22-10-2026)

`AgentVersieMelding` heeft een knop **⬇ Installer x downloaden** (`GET /agent/installer` in Program.cs: de nieuwste
`MdeAgent-setup-*.exe` uit `AgentUitgave.NieuwstePad()`, achter login als die aan staat; een werkplek is ook aangemeld)
en **📋 Map kopiëren** (pad van installeer.bat, `mdeKopieer` in App.razor met terugval op execCommand zonder https).
Een `file://`- of `\server`-link kan niet: de browser blokkeert die vanaf een webpagina. De gedownloade setup vraagt
zelf om beheerderrechten; de tokenpagina leeg laten houdt het bestaande token. Getest: download (200, 88 MB) en kopiëren,
lokaal met een tijdelijk geforceerde melding. Niet getest: installeren via de download (SmartScreen kan waarschuwen,
de setup is niet ondertekend). Getest door de gebruiker: download en installeren werken, maar hij vulde het token
opnieuw in (de tokenpagina stond er altijd). Nu slaat installer.iss die pagina over als agent.json al een token heeft
(`HeeftToken`, `ShouldSkipPage`); wijzigen kan met `installeer.bat /token`. Compileert (ISCC), komt mee met de
volgende agentbuild; het overslaan zelf is nog niet getest.

## Firmware teruggevallen na herstart (agent 1.21.1, 22-10-2026)

Product 738 (Swivel SN 40): FoE-laden meldde "firmware 1.0.9 geladen, drive meldt 1.0.9", na EEPROM vullen en
herstart gaf uitlezen 1.0.8 (andere borden hielden 1.0.9). `drives.py` leest 0x100A live, dus geen cache in de app:
vermoedelijk een OTA-rollback in de ESP32 (de nieuwe image markeert zich niet als goed,
`esp_ota_mark_app_valid_cancel_rollback()`); dat is aan de firmware, niet aan de app.
- **Waarschuwing bij uitlezen** (`ExemplaarWerk.ControleerTerugval`, EtherCAT-route, na `ControleerDrives`): per
  positie het laatste wat de historie over de firmware zegt, "Drive N (...): firmware X geladen, drive meldt Y" of
  "Drive N uitgelezen (...): ..., firmware Z". Is dat het laden en meldt de drive nu iets anders (`VersieGelijk`), dan
  een regel in `_driveFouten` (geen NO-GO). Na opslaan van het uitlezen verdwijnt hij dus. Laden via USB (esptool,
  "Firmware geladen (ESP32): ...") telt niet mee: noemt geen positie en schrijft het hele flash.
- **Agent 1.21.1**: `drives.py` geeft bij eigen MDE-slaves `mde.kale_versie(0x100A)`, dus "1.0.9" in plaats van
  "v1.0.9", net als firmware laden en de EEPROM.
- **Patroon** (historie 22-10-2026): alleen boards die met **1.0.8** binnenkwamen (SN 38-42, via USB geflasht,
  vermoedelijk met rollback in de bootloader) vallen terug; boards van 1.0.3/1.0.7 (SN 15-19) houden 1.0.9. Na een
  tweede keer laden meldde 738/740 wel 1.0.9, maar toen zat er geen herstart tussen laden en uitlezen.
- **Agent 1.21.2, controleherstart** (`mde._controle_herstart`, na de versiecontrole in `_werker_firmware`, uit te
  zetten met `controle: false`): nog eens INIT → BOOT → INIT (de Swivel herstart bij het verlaten van BOOT),
  `_wacht_terug`, 0x100A opnieuw. Anders dan net geladen = taak faalt ("teruggevallen", historie MISLUKT). Of hij echt
  herstartte: PDI-watchdogteller van de ESC (0x0443) voor/na; niet veranderd = `controle: "geen herstart"`, de app
  zet dan "(controleherstart niet gezien: …)" achter de historieregel, "bleef" geeft ", ook na een controleherstart".
  Getest met nagebootste objecten; **niet op een echte Swivel**: of BOOT → INIT zonder bestand herstart, of een
  ESP32 met een onbevestigde update BOOT wel aanneemt, en of 0x0443 op de LAN9252 optelt.

## Tray-icoon van de agent (agent 1.21.0, 22-10-2026)

`MdeAgentTray.exe` (tweede EXE in `MdeAgent.spec`, `console=False`, startpunt `tray_start.py`, code `mde_agent/tray.py`;
tijdens ontwikkelen `python -m mde_agent --tray`). Draait in de sessie van de gebruiker; start voor iedereen bij het
aanmelden (snelkoppeling in `{commonstartup}`) en na installeren meteen (`runasoriginaluser`). Peilt elke 3 s
`/health` (+ `/jobs/<id>` met het token uit agent.json voor de naam van de taak) en de service. Kleur groen klaar /
blauw bezig / grijs service gestopt / rood antwoordt niet. Menu: status, Lopende taak stoppen (`/jobs/<id>/stop`),
Agent herstarten/stoppen/starten, Logboek openen, EverythingApp openen, Tray-icoon sluiten. Eén per gebruiker (mutex
`Local\MdeAgentTray`).
**Servicerechten** (besluit gebruiker: iedereen mag): installer.iss zet met `sc sdset` voor Authenticated Users
start/stop/query op de service MdeAgent (SDDL met `(A;;CCLCSWRPWPDTLOCRRC;;;AU)`); `tray._service` opent de service
met alleen START|STOP|QUERY_STATUS (niet SERVICE_ALL_ACCESS zoals win32serviceutil). Installer en verwijderen doden ook
`MdeAgentTray.exe`. `pystray` en `pillow` in requirements.txt. Getest: plaatjes, peilen tegen de draaiende 1.20.2 op de
ontwikkel-pc, menu; niet: herstarten als gewone gebruiker (na installeren met de nieuwe rechten).

## Programmeren en testen: eerst uitlezen; node-adressen met het echte type (22-10-2026)

- **Eerst uitlezen** (wens gebruiker): in `ExemplaarWerk` staan Programmeren, Node-adressen en Testen in een
  `fieldset disabled="@Vergrendeld"` (`ToonUitlezen && !_uitgelezen && !_tochDoor`), met erboven een melding en de knop
  "toch doorgaan" (print die niet antwoordt). `_uitgelezen` wordt gezet als het uitlezen iets vond: `Beoordeel` met minstens
  één drive, eRob via CAN, of de servo. Per exemplaar opnieuw (component heeft @key op het product).
- **Node-adressen**: de kolom Slave toonde de EEPROM-naam ("Capitan Drv" bij een Everest). Nu `NoemAliasSlaves`: positie-
  naam van het product + type uit het uitlezen (`DriveRegel.TypeUitTabel`) of de drivetypen-tabel op productcode/vendor;
  de EEPROM-naam staat in het wolkje. Gebouwd; niet in de browser gezien (geen agent/login lokaal).

## Bel = berichtenbox: altijd open, historie, berichten aan collega's (22-10-2026)

Wens gebruiker: het "messageboard" altijd toegankelijk; gelezen/ongelezen, historie bewaren tot de eigenaar wist; een
bericht naar een collega. `Components/Layout/MeldingBel.razor`: de bel staat er altijd (grijs zonder iets nieuws; getal =
goed te keuren + ongelezen). Venster "Berichten": Goed te keuren (zoals voorheen), dan alle meldingen en berichten
(`IMeldingRepository.AlleAsync`, nieuwste 200), filter Alles/Ongelezen, per regel ✓/○ (gelezen/ongelezen,
`ZetGelezenAsync`), ↩ antwoorden (alleen bij een bericht van een collega), ✕ wissen (vraag; `WisAsync` alleen op
`WerknemerID` = jij). Klikken op een melding met link zet hem op gelezen (verbeterverzoek: zelfde tabblad, anders nieuw).
**✉ Nieuw bericht**: collega kiezen (`IUrenRepository.GetWerknemersAsync`, actief, zonder jezelf), tekst tot 1000 tekens
-> `StuurBerichtAsync` (Soort `bericht`, `VanWerknemerID`, OrderID = bericht waarop geantwoord) + `MeldingSignaal`.
`Melding` heeft nu `Gelezen`, `VanId`, `Van` (init-eigenschappen, constructor ongewijzigd). **`Meldingen_Berichten_MariaDB.sql`
zelf draaien** (kolom VanWerknemerID, Tekst 1000); zonder kolom werkt de box wel, maar sturen niet (melding in het venster).
Gelezen meldingen werden al nooit gewist, dus de historie is er meteen. Gebouwd; leesquery op de database gecontroleerd;
de bel zelf niet in de browser bekeken (zonder login geen werknemer).

## PO klant: verplicht project, PO-bedrag als projectbudget (22-10-2026)

**18-11-2026 (verzoek Edwin):** `POKlantVenster.MaakFactuur` geeft het project van de PO mee in het `FactuurVoorstel`
(`ProjectId`, `Project`), zodat de nieuwe factuur meteen aan dat project hangt (`VerkoopFactuurVenster` nam die velden
al over, bv. bij een verkooporder). Geldt voor ＋ Factuur bij een termijn; een bestaande factuur koppelen laat het
project van die factuur ongemoeid. Gebouwd, niet in de app nagespeeld (de factuur opslaan schrijft naar productie).

Wens gebruiker: bij een PO klant een verplicht **Project**; bij toevoegen gaat het projectbudget omhoog, bij wissen
weer omlaag. Kolom `PO_Inkomend.Project-id` (**`PoProject_MariaDB.sql`, zelf draaien**; zonder kolom geen veld en
geen budgetkoppeling). In `POKlantVenster` onder Klant het `ProjectVeld` (projecten van de klant), verplicht bij
opslaan (ook bij een oude PO zonder project). Lijst PO klant: kolom Project.
`IPOKlantRepository.BewaarAsync` (zelfde transactie) -> `BudgetVolgtPoAsync`: geen budgetregel met `POklant` = deze PO
-> nieuwe regel "PO <nummer> · <omschrijving>" met het PO-bedrag (alleen bij een nieuwe PO of een ander project, zodat
een op de tab Budget gewiste regel niet terugkomt); wel een regel -> mee naar het project van de PO, en het bedrag volgt
de PO zolang het gelijk was aan het oude PO-bedrag (met de hand aangepast budget blijft). `WisAsync` wist ook de
budgetregel(s) van de PO. Gebouwd; niet getest tegen de database (zou schrijven).

## Projecten: tabs Budget en Budget verdeling (22-10-2026)

Overgezet uit Access (Project/werkorder registratie, formulieren BudgetProject en ProjectBudgetVerdeling; VBA in
`Migration_Analysis\VBA_Source`). Alleen **Directie en Budgetverantwoordelijke** zien de tabs (`Projecten.MagBudget`,
besluit gebruiker). `Components/ProjectBudget.razor` + `Services/IProjectBudgetRepository.cs`, geen nieuwe tabellen:
- **Budget**: regels in `BudgetProject` (Omschrijving, Bedrag, POklant = `PO_Inkomend.PO_inkomendID`, Opmerking; Factuur*
  alleen tonen). PO-keuze = PO's van de klant van het project; kiezen stelt zoals Access het PO-bedrag voor (leeg bedrag =
  overnemen, anders vraag). % van PO = bedrag / PO-bedrag (NVT zonder PO). Vergrootglas = PDF van de PO (FileStore,
  StoreType 20, MasterID = PO). Opmerking van de gekozen regel onderaan, totaal rechts. Toevoegen en verwijderen (vraag).
- **Budget verdeling**: alle niet-verwijderde werkorders met `Workorders.Budget` (in te vullen), Doorbelasten
  (`ProjectVelden.DoorbelastBasis`), % van het projectbudget; onder: totaal werkorders (en %), totaal project, overschot
  (rood als negatief). De tabel `budget` (per werkorder, leeg) wordt niet gebruikt.
Bedragen Nederlands invoeren ("12.500,50"). Lokaal bekeken met project 218183 (budget 248.940, werkorders 273.200, dus
-24.260); niet geklikt om te wijzigen (zou in de echte database schrijven).

## Uitgaande facturen: project per factuur in plaats van werkorder (22-10-2026)

Wens gebruiker: koppelen aan een **project**, niet aan een werkorder. Nieuwe kolom `Invoices.Project-id`
(**`FactuurProject_MariaDB.sql`, zelf draaien**; zonder kolom blijft het veld leeg en wordt het niet opgeslagen).
`Workorder-id` is NIET IN GEBRUIK (op 22-10-2026 was geen enkele factuur gekoppeld, dus niets over te zetten; het oude
script staat zo gemarkeerd). `Components/ProjectVeld.razor` = zelfde opzet als `WerkorderVeld` (leeg = projecten van de
klant, typen = alle projecten op nummer/omschrijving/klant, alle woorden; "ook gesloten" = ProjectStatus 0), met
`IVerkoopFactuurRepository.ZoekProjectenAsync` / `ProjectenVanKlantAsync` (`FactuurProject`). Lijst: kolom **Project**
(nummer; wolkje omschrijving en klant). `SelectieProject` in Invoices is iets anders (uren ophalen). De zoekquery is
op de echte database gecontroleerd; kiezen en opslaan niet in de browser getest (rechten Financial/Directie nodig).
`WerkorderVeld` blijft bestaan (herbruikbaar), maar wordt hier niet meer gebruikt.

## Uitgaande facturen: werkorder per factuur (19-10-2026) — vervangen, zie hierboven

Nieuwe kolom `Invoices.Workorder-id` (`FactuurWerkorder_MariaDB.sql`, gebruiker voert uit; zonder kolom blijft het veld
leeg en wordt het niet opgeslagen). In het factuurvenster onder Referentie het veld **Werkorder**
(`Components/WerkorderVeld.razor`, herbruikbaar): leeg zoekveld = werkorders van de klant van de factuur
(`IUrenRepository.WerkordersVanKlantAsync`, Projects.Customer-id), typen = alle werkorders; vinkje "ook gesloten";
pijltjes/Enter/Esc. Intern veld: ook na versturen aan te passen (buiten `regelsVast`), alleen met recht Financial/Directie.
`ZoekWerkordersAsync` zoekt nu op **alle woorden** (bv. "tembo bsl"), ook in de WerkorderKiezer.
Lokaal getest t/m kiezen (Amcor-werkorders, "tembo bsl"); opslaan niet getest.
In de lijst een kolom **Werkorder** (nummer; wolkje = klant, project, werkorderomschrijving), via één subquery in
`ZoekAsync` met CHAR(31) als scheiding. Ruimte (wens gebruiker): blok rechts 21 → 17rem, tabel min-width 88 → 92rem
(omschrijving houdt ~11rem).

## Product uitlezen: drives via de halffabricaten (16-10-2026)

"Automatisch uitlezen" (ExemplaarWerk) eiste attributen met een bron `drive:n:serienummer`; een product (bv. MPR-1) heeft
die niet, zijn drives horen bij de halffabricaten in de samenstelling. Nu **productmodus** (`ProductModus`: geen
drive-attributen, wel driveposities bij het producttype): de verwachte assen zijn de driveposities (`VerwachteAssen`),
type/firmware worden per positie gecontroleerd zoals altijd, en per gelezen serienummer zoekt
`IProductRepository.ZoekOpDriveSerienummerAsync` het halffabricaat (attribuut met bron drive:/can:…:serienummer) en
`KoppelHalffabricaten` vergelijkt met `GetOnderdelenAsync` (Producten.ParentProductenID): ✓ / "niet in de samenstelling"
(NO-GO) / onbekend (melding). Er wordt **niets opgeslagen** in productmodus. eRob via SDO heeft geen elektronisch
serienummer en is niet te koppelen. Query getest: SN 2148397740 → MPR-PCBA-RZ (576) in MPR-1 (330). Niet getest met
de agent/hardware.

## Materiaal inboeken (16-10-2026)

`/bestellingen/ontvangst` (Bestellingen ▸ Ontvangst ▸ Materiaal inboeken), `Components/Pages/Ontvangst.razor` +
`Services/IOntvangstRepository.cs`. Vervangt Orders_incoming_goods + _signoff + MateriaalGeleverd (Access).
- Lijst: `Orders.Status` 4 of 5 (zoals Access), zoeken op PO/leverancier/werkorder/project/klant/besteller. Er staan er
  ~480, waarvan veel oude die nooit helemaal zijn afgetekend.
- **Hele pakbon in één keer** (besluit gebruiker): pakbon (max 30, of "Onbekend"), "Ontvangen door" (standaard de
  aangemelde medewerker), per regel "Nu geleverd" vooraf ingevuld met wat open staat, opmerking. Meer dan open = vraag.
- Aftekenen (één transactie): per regel `OrderItemsDelivered` (pakbon, NOW, door, Remark) en bij een artikel
  `VoorraadMutaties` +aantal, event 4, status 1, WerkorderID van de bestelling (zoals Access MateriaalGeleverd).
  Alles binnen → zoals `OrderComplete`: Status 6, AllesIsGeleverd, Delivered date/by, Log_Orderchanges.
- **Toeslag/correctie-regels hoeven niet geleverd** (Access telde ze wel mee voor "compleet").
- Compleet → altijd een melding (📦) in de bel van NotifyTo of de besteller; mail "PO-n van LEV is compleet geleverd"
  alleen als `Notify_when_delivered` (zoals Access; nieuwe opmaak, `BestelMail.GeleverdHtml`), via eigen Gmail/alias.
- Weggelaten (besluit gebruiker): projectkrat scannen (nooit gebruikt), voorraadorders verdelen (4 van 1.362, in Access
  waarschijnlijk stuk door `MagazijnID`), mail per regel (nooit gebruikt).
- Lokaal getest t/m het scherm (PO-18351); **Aftekenen niet getest** (schrijft in de echte database).
- **Oude bestellingen opruimen** (alleen Directie, knop 🧹 bovenaan): bestellingen in status 4/5 besteld vóór een datum
  (standaard 1 januari van dit jaar; besteldatum leeg telt mee), vinkje per bestelling, dan `OpruimenAsync`: Status 6,
  Delivered date/by, logregel "opgeruimd, niet afgetekend". **Geen** leveringen of voorraadmutaties, AllesIsGeleverd
  ongewijzigd, geen mails/meldingen. Niet in de browser getest (lokaal geen Directie).

## Bestellingen: officiële inkoopopdracht als PDF (18-11-2026)

Wens gebruiker: de Access-knop "Genereer officiele order" (rapport `Orderdoc_Main` / `Orderdoc_Main_EN`; Access stuurde
`PO-n.pdf` mee met de bestelmail als `Relations.GenereerOfficieleOrder` aan stond, nu alleen bij VA-Imaging), en de PDF
ook bij de documenten van de bestelling.
- `Services/InkoopOrderPdfService.cs`: `MaakAsync(BestelMailGegevens, aanhef)` (zelfde gegevens als de mail, dus
  `IBestelRepository.BestelMailAsync`), `Html(...)` en `BewaarAsync(orderId, pdf, vervang, werknemerId)`. Opmaak en
  afdruk van `FactuurPdfService` (`Begin`, `Meta`, `NaarPdfAsync` via Edge; kop, logo en kleur van de BV die bestelt,
  `Orders.BvID`); afzender en leveranciersadres via `IVerkoopOrderRepository.AfzenderAsync` / `KlantAdresAsync`.
- Inhoud zoals Access: leverancier met t.a.v., Onze referentie PO-n, datum (vandaag), aanhef, "Graag bestellen wij …",
  regels (aantal met eenheid, artikel, [OC], omschrijving, leverdatum, prijs/st, korting, totaal), ordertotaal, melding
  (Purchasenote), groet met naam, functie (`Werknemers_Functie` via `id_functie`), mail, mobiel en handtekening. Erbij:
  afleveradres en factuuradres van een andere BV (zoals de mail). Weggelaten: de e-maildisclaimer.
- **Voorwaarden** (Metaalunie) staan zoals in Access in de code; eigen tekst met
  `Bestellingen:InkoopVoorwaarden` / `InkoopVoorwaardenEn` (een spatie = geen). Een verschil met Access, besluit
  gebruiker 18-11-2026: "Uw inkoopvoorwaarden wijzen wij uitdrukkelijk van de hand" is "Uw verkoopvoorwaarden …"
  geworden (op een inkooporder gaat het om de voorwaarden van de leverancier). De Engelse tekst is een eigen vertaling
  ("… your terms and conditions of sale").
- **Handtekening** = `Werknemers.Handtekening` (longblob, alleen bij werknemer 1, 3 en 23): een Access-OLE-object
  "Afbeelding" met na "DIB\0" breedte, hoogte, lengte en dan de bitmap zonder bestandskop. `HandtekeningDataUri` zet er de
  14 bytes "BM…" voor (ook bij BI_BITFIELDS, 3 maskers) en geeft een data-URI; Edge toont die .bmp gewoon.
- **Knoppen in de statusbalk op een vaste plek** (wens gebruiker 19-11-2026: "zodat ze nooit verspringen"):
  `.volgende-knoppen` is een raster met vier vakken van vaste breedte (11.4 / 7.5 / 6.4 / 13.4 rem, net breed genoeg voor
  de langste tekst) en er staan altijd dezelfde vier knoppen: mail (Offerte aanvragen bij Aanmaken, anders Bestelling
  versturen; aan bij Aanmaken en In bestelling), de volgende stap (uit na Wacht op levering), Afkeuren (uit zonder
  `MagAfkeuren`) en Genereer officiële order (aan vanaf In bestelling, zoals op tab Documenten). Uit = grijs met de
  reden in het wolkje; `HeeftKnoppen` is vervallen. Onder 1850px staan de statuslampjes onder de knoppen, onder 1350px
  de knoppen twee aan twee. Lokaal nagemeten bij Aanmaken, In bestelling en Wacht op levering (zelfde x-posities).
- **Waar**: knop "📄 Genereer officiële order" in de statusbalk vanaf In bestelling en bovenaan tab Documenten vanaf In
  bestelling (`Bestellingen.razor` > `GenereerOfficieleOrder`: maken, bewaren, tab Documenten, voorbeeld openen). In
  `BestelMailVenster` (alleen de bestelling, niet de aanvraag) een vinkje "Officiële inkoopopdracht meesturen" (standaard
  = `BestelMailGegevens.OfficieleOrder`) met Bekijken (blob-url rechts in plaats van het mailvoorbeeld); bij versturen
  los vooraan als bijlage (buiten de ZIP) en daarna bij de documenten.
- **Bewaren** (FileStore StoreType 4): status <= In bestelling = over de vorige `PO-n.pdf` heen (concept); daarna een
  versie ernaast (`PO-n (2).pdf`), zodat wat de leverancier kreeg blijft staan.
- Getoetst: PDF van PO-15826 naast het Access-exemplaar (`C:\MDE_data\PO-15826.pdf`), NL en EN, met handtekening,
  opmerking, afleveradres en OC-kolom (scratchpad-console `potoets`, alleen lezen); lokaal de knop en Bekijken in het
  mailvenster. **Niet getest** (schrijft naar productie): `BewaarAsync` en het echte versturen met de PDF erbij.
- Opgevallen: bij de eerste proef gaf Edge een keer "Edge heeft geen PDF gemaakt" (koude start op de ontwikkel-pc, daarna
  niet meer); `FactuurPdfService` ongewijzigd gelaten.

## Bestellingen: mail aan de leverancier (16-10-2026)

Vervangt `Mail_Click` + `Create_order_request_Mail` / `Create_order_Mail` (Access stelde een Outlook-mail samen).
Knoppen in de statusbalk: **✉ Offerte aanvragen…** bij Aanmaken (PI-), **✉ Bestelling versturen…** bij In bestelling (PO-).
`Components/BestelMailVenster.razor`: links Van/Aan/CC/onderwerp/aanhef en de bijlagen, rechts het voorbeeld (iframe
srcdoc); Versturen via de eigen Gmail (`MailService.Eigen`), op een werkplek via de alias. Opbouw in `Services/BestelMail.cs`.
- Inhoud zoals Access: taal 0 = NL, anders EN (geen Duits); onderwerp "AANVRAAG prijs levertijd PI-n" / "REQUEST price
  and delivery time PI-n" / "Order: PO-n"; aan = `Contacts.mail` van `Orders.Contact`; cc admin@mde-automation.nl, bij de
  bestelling ook `CCmailadressBijBestelling` (vinkje, als `CCbijBestelling`); OC-kolom als `Relations.GebruikOCcodes`
  (`Artikelen.OCcodeOmron`); "LET OP: DIT IS GEEN OPDRACHT" bij de aanvraag; prijzen + totaal alleen bij de bestelling;
  Purchasenote en afleveradres als blokken; ondertekening van wie verstuurt (niet-persoon → besteller).
- **Nieuwe opmaak** (wens gebruiker): inline-stijlen, blauwe tabelkop, zebra, logo als ingebed plaatje (`cid:logo-mde`,
  `wwwroot/logo-mde.png`; `MailService.VerstuurAsync(html: true, ingebed: …)` maakt multipart/related), adresregel van MDE
  uit Relations (`Bestellingen:EigenRelatieId`, standaard 5254). Weggelaten: lege prijskolommen in de aanvraag, de
  voettekst-.htm's uit Google Drive. Het "officiële order"-PDF is er sinds 18-11-2026 wel, zie de sectie hieronder.
- Bijlagen = StoreType 3 van de regels (vinkje per bestand), grootte van schijf; ZIP (`PI-n.zip`/`PO-n.zip`) voorgesteld
  boven 20 MB, maximaal 24 MB (Gmail). "Verouderd" = bij hetzelfde artikel een nieuwere StoreType 2 met dezelfde naam
  (Access keek alleen naar de naam).
- Controles (`BestelMail.Controles`): contact, regels, compleet afleveradres = blokkerend; afwijkende standaardcontact,
  leverdatum in het verleden, oude bijlagen, regels zonder prijs = waarschuwing. Aanhef leeg → invullen en (vinkje) opslaan
  in `Contacts.Aanhef`, zoals Access vroeg.
- Vrije tekst = de **Melding op orderformulier** (`Orders.Purchasenote`, het gele blok): in het venster aan te passen
  (voorbeeld volgt direct) en bij versturen opgeslagen bij de bestelling (besluit gebruiker; geen apart tekstvak).
- Na versturen: `Orders.MailAangemaakt` = nu, regel in `Log_Orderchanges` (groep Mail); bij de bestelling meteen de vraag
  "Nu op Besteld zetten?" (Access: "Vergeet de status niet vooruit te zetten").
- Lokaal getest t/m het voorbeeld (PO-18241, PI-18330); **echt versturen niet getest**.

## Bestellingen: Volgende, goedkeuren en de bel (16-10-2026)

In Access was dit nooit goed ingericht (de laatste ~1.400 orders sloegen status 1 en 2 over). Besluiten gebruiker:
- Knop **Volgende ▸** (bij In bestelling: **Besteld ▸**); regels in `Services/BestelFlow.cs` (zonder database).
  Aanmaken → werkorder verplicht (+ InkoopToegestaan), minstens één regel, toeslagen zoals Access (minimum orderbedrag
  → regel "Ordercosts", next-day → "Next-day delivery fee", `Toeslag` = 1). Totaal ≤ `Werknemers.GoedkeurTarief` van
  wie drukt, of Directie → In bestelling; anders Goedkeuring PM. **PM = `Projects.ProjectResponsible`** van het project
  van de werkorder; is de besteller zelf de PM, dan meteen Goedkeuring Directie.
- Goedkeuring PM: alleen de PM of Directie; ≤ GoedkeurTarief van de PM (of PM is Directie) → In bestelling, anders
  Goedkeuring Directie (**grens = die van de PM**, niet de vaste € 2.500 uit Access). Goedkeuring Directie: alleen Directie.
- In bestelling → Besteld: elke regel prijs of schatting (Access), vraag e-mail bij gereed (`Notify_when_delivered`),
  `DirectGeleverdBijBestellen` → meteen Gereed. Wacht op levering → nog in Access.
- Datum/wie per stap via de bestaande `ZetStatusAsync` (`BestelVelden.StatusVelden`).
- Statusknoppen (vrij springen) alleen voor Directie; anders alleen weergave.
- **Afkeuren…** (wie in die stap mag goedkeuren, reden verplicht): terug naar Aanmaken, regel "[datum] Afgekeurd door X:
  reden" onder `Orders.Remark` (interne opmerking), melding soort "afgekeurd" (❌ in de bel) aan de besteller.
- **Bel** (`Components/Layout/MeldingBel.razor`, bovenbalk, alleen zichtbaar als er iets is: rood ! + aantal): goed te
  keuren (`TeKeurenAsync`: status 1 met jou als PM, status 2 als je Directie bent; volgt uit de status) en meldingen
  (`IMeldingRepository`, tabel `Meldingen` uit `Meldingen_MariaDB.sql`). Klik = `bestellingen?order=ID` in een nieuw
  tabblad. Na goedkeuring tot In bestelling krijgt de besteller een melding "goedgekeurd, je kunt bestellen".
  Ververst elke minuut en meteen via `MeldingSignaal` (singleton) als iemand op de server iets doorzet.
- Lokaal alleen getest zonder gebruiker (openen via ?order=, knop uit met reden, statusknoppen uit); de stappen zelf
  schrijven in de echte database en zijn **niet getest**.

## Bestellingen: standaardwaarden van de leverancier en afleveradres (16-10-2026)

Zoals `FillInDefaults_Order` in Access (na aanmaken en na wisselen van leverancier, `OrderSupplier_AfterUpdate`):
`IBestelRepository.LeverancierStandaardAsync` + `VulStandaardAsync` zetten contactpersoon (`Relations.OrderContact-id`),
taal (`OrderLanguage`), standaard leverdatum (`OrderTime`, alleen als `Orders.DefaultLeverDatum` leeg is; volgende werkdag
ma-vr + levertijd - 1, Access telde vanaf het weekend een dag verder) en het afleveradres. Heeft de leverancier een
`DefaultVerzendAdres`, dan de vraag "Afleveren bij … ?": in de popup Nieuwe bestelling als Ja/Nee (Aanmaken wacht erop),
bij wisselen van leverancier via `Bevestig`. Ja = `AfleverKlant-id`/`AfleverTAV-id` van de leverancier, Nee = leeg.
"Ter attentie van" toont nu de contactpersonen van het afleveradres (lijst `AfleverContact`; was die van de leverancier).
**CC bij bestelling** (`CCbijBestelling`, `CCmailadressBijBestelling`) vroeg Access pas bij het versturen van de mail; die
staat nog niet in de app, dus nu alleen zichtbaar in het blok Leverancier. De vraag hoort bij het toekomstige versturen.
Lokaal getest t/m de vraag (Schur B.V. -> Smits Service); het wegschrijven niet (echte database).

## Bestellingen: werkbalk boven de regels, Plakken uit klembord (16-10-2026)

**Plek van knoppen die regels toevoegen** (besluit gebruiker): de werkbalk boven de regels: "+ Regel" en het menu
"Importeren ▾". In dat menu staan "📋 Plakken uit klembord" (sinds 19-10-2026, was een eigen knop), "📷 Uit screenshot of
PDF" en de andere imports uit het Access-formulier "Order sub form" (SMC- en Solar-website, Materialise-prijzen; nu grijs
met "volgt").

**Plakken uit klembord** (`Components/PlakVenster.razor`) vervangt `PasteFromClipboard_Click` (Access, "Order sub form"):
- Klembord via `wwwroot/klembord.js` (`navigator.clipboard.readText`); mag dat niet, dan Ctrl+V in het vak.
- Lezen in `Services/KlembordBestelling.cs`: tabs, kopregel; kopwoorden uit Access' lokale tabel `General_Settings`
  (Keyword…) staan nu als constanten daar. Inventor-add-in: `BomExport` (Aantal, Artikelnummer, Omschrijving). Regels
  zonder aantal doen niet mee.
- Artikel zoeken `ZoekPlakArtikelAsync` in de volgorde van Access (ArtikelSupplier bij deze leverancier, ArtikelCodeMDE,
  ArtikelID, `@ArtikelSearchlist.Filtered`, ArtikelCodeFactory); gevonden = fabriekscode en OmschrijvingNL.
- Geen prijs geplakt: schatting zoals `GetSchatting` (`KlembordBestelling.Schatting`). **Anders dan Access**: de schatting
  wordt niet teruggeschreven in `Artikelen.SchattingsKostprijsStuk`, en `needed-by` wordt niet gezet (net als "+ Regel").
- Bijlages zoals `VoegBijlagesToe`: per soort die de leverancier wil (`Relations.ExportPDF/DXF/STP/STL`), alleen voor
  artikelen in `@ArtikelListInventor`, nieuwste versie per bestandsnaam (zoals `sp_FileStore_Order_Bijlages`); precies
  één = gekopieerd als StoreType 3, geen of meer = opmerking (zelf toevoegen via 📎).
- **Nieuw t.o.v. Access**: eerst een voorbeeld (gevonden artikel, prijs/schatting, bijlages ✓/ontbreekt/meerdere, vinkje
  per regel), dan Toevoegen; daarna een verslag.
- Lokaal getest t/m het voorbeeld (PO-18352, Jansen Tholen: PDF/DXF/STP); **Toevoegen niet getest** (schrijft in de
  echte database), en het automatisch lezen van het klembord op de server (https, browser vraagt toestemming) ook niet.

## Migratie Uitgaande facturen (okt 2026)
- Analyse van het Access-formulier: `..\FacturenUitgaand_analyse.md`. In fasen (besluit gebruiker):
  1 overzicht (klaar: `Pages/UitgaandeFacturen.razor`, `IVerkoopFactuurRepository`), 2 nieuw/aanpassen met
  regels en artikelen (klaar: `Components/VerkoopFactuurVenster.razor`; regels worden bijgewerkt, niet
  gewist en opnieuw geschreven, zodat de urenselectie blijft staan), 3 uren importeren + tarieven (klaar:
  `Components/UrenImportVenster.razor`, `IUrenImportRepository`; de rekenregels van Access' `calctarief`
  staan zonder database in `Services/Tariefregels.cs`), 4 PDF (klaar: `Services/FactuurPdfService.cs` maakt
  HTML en laat Edge headless er een PDF van maken; nieuwe opmaak op verzoek van de gebruiker; logo's en extra
  regels per BV in `Templates/Factuur/`; `Components/FactuurVersturenVenster.razor` mailt via de eigen Gmail,
  zet de PDF's in de filestore (StoreType 5) en eventueel `Facturen:Map`), 5 betalingscheck (klaar:
  `Components/BetalingscheckVenster.razor`; regels zonder database in `Services/Betalingsmatcher.cs`: per
  ontvangst op de BV-rekening alle los genoemde factuurnummers optellen, voorstellen, gebruiker vinkt aan;
  terugtoets 2025-2026: 414 van 510 betaalde facturen teruggevonden). Alle fasen klaar.
- **Ja/nee-velden in Invoices staan als -1 én 1** (Access schreef -1). Altijd `<> 0` testen; de view
  `@UitgaandeFacturen` rekent overdue met `<> 1` en is daardoor fout voor ~700 betaalde facturen.
  Schrijven: `SentToClient` en de `Uren`-vlaggen als **-1** (Access filtert op "-1*"), `Betaald` als 1
  (Access' filter Betaald zoekt "1*").
- Btw zoals Access: `Floor(ex * 21) / 100` (afkappen, niet afronden). Access rekende in double en kwam
  bij 3 van 556 facturen een cent lager uit; de app rekent in decimal.
- `InvoiceHours` hangt met ON DELETE CASCADE aan `Invoices`; de crossref met banktransacties niet.

## Migratie Vaste lasten (okt 2026)
- Analyse: `..\VasteLasten_analyse.md`. Klaar: `Pages/VasteLasten.razor` (lijst + jaaroverzicht + komende 60 dagen),
  `Components/VasteLastVenster.razor`, `IVasteLastenRepository`, rekenregels in `Models/VasteLast.cs`.
- **`Incassodatum` blijft zoals Access** (besluit gebruiker): wekelijks = weekdag 1-7, maandelijks = dag van de
  maand, kwartaal en jaarlijks = dag van het jaar in het lopende jaar (kwartaal in jan-mrt). `VasteLast.Dag/Maand`
  is de leesbare vorm; `NaarIncassodatum`/`VanIncassodatum` vertalen. Rondreis getoetst: 31 van 33 gelijk, de 2
  andere zijn kwartaallasten die Access in december opsloeg (zelfde betekenis).
- Access' Liquiditeitsoverzicht leest kwartaal/jaarlijks als dag van de maand en mist zo die lasten (nog niet gemigreerd).

## Migratie Liquiditeitsoverzicht (okt 2026)
- Klaar: `Pages/Liquiditeit.razor` (alleen lezen), `ILiquiditeitRepository`, rekenregels zonder database in
  `Services/Liquiditeitsrekenaar.cs`. Vervangt `Report_LiquiditeitsOverzicht` en de twee formulieren 'Te laat'.
- BV's te kiezen (standaard `Relations.MDEBV`), periode 30/60/90 dagen (besluiten gebruiker). Saldo, facturen en
  btw tellen consequent voor dezelfde BV's; vaste lasten altijd.
- Start = laatste dag met banktransacties; al vervallen op die dag = 'te laat' (verkoop alleen als verstuurd),
  anders op de vervaldatum in de prognose. Twee lijnen zoals Access: saldo − te laat aan leveranciers en
  saldo + te laat van klanten.
- Access-fouten die hier niet meer zitten: saldo via DLast zonder volgorde; facturen van alle BV's tegen het saldo
  van alleen MDE-BV's; vaste lasten kwartaal/jaar op de verkeerde dag; dubbeltelling tussen bankdatum en vandaag.

## Migratie Betalingen klaarzetten (okt 2026)
- `Pages/BetalingenKlaarzetten.razor`, `IBetalingRepository`, `Models/Betaling.cs`, SEPA in `Services/Sepa.cs`
  (pain.001.001.03, per BV een bestand, uitvoerdatum vandaag, zoals `ExportBetalingen_Click`). De hulptabel
  BankExport uit Access is niet nodig: de regels staan in het geheugen van het scherm.
- Bron = Access-query BetalingenKlaarzetten: goedgekeurd, niet betaald, niet SEPAverzonden, BV met MDEBV,
  leverancier zonder AutomatischIncasso. Filter "vervalt na" (NogDagen > waarde, standaard -3) en BV.
- Er wordt betaald wat geselecteerd **en zichtbaar** is (Access nam ook selecties buiten het BV-filter mee).
- IBAN/BIC wijzigen gaat ook naar `Relations` (met bevestiging); tenaamstelling en omschrijving alleen voor het
  bestand. Markeren: `SEPAverzonden = -1`, `SEPADoor`, `SEPAop`, regel in Opmerking (alleen als die past, varchar 200).
- Bestand in `Betalingen:SepaMap` (standaard `\\172.16.1.4\data\Administration\Finance\SEPA`) en als download.
- Later via de betaal-API van de Rabobank i.p.v. het bestand (wens gebruiker): alleen de stap in `MaakSepa` vervangen.
- Niet overgenomen: de verborgen knop "meerdere betalingsdata" (vaste MDE-rekening in de code).

## Migratie Bankrekeningen (okt 2026)
- `Pages/Bankrekeningen.razor` (Financiën ▸ Bank), beheermethodes in `IBankRepository` (`BeheerLijstAsync` enz.).
  Access had alleen nummer, omschrijving en BV (BV = `Relations.Werkmaatschappij`); nieuw is wie de rekening
  mag zien (`BankRekeningRechten`, bepaalt Banktransacties), alleen te wijzigen met het recht Directie.
- Rekeningnummer = IBAN zonder spaties (zo koppelen de transacties, op tekst). Niet te wijzigen zolang er
  transacties aan hangen; wissen alleen zonder transacties, `Passen` en `BankReferentieNegeren` (FK's).
- Wie een rekening toevoegt krijgt er meteen zelf recht op.

## Migratie PO's van klanten (okt 2026)
- Access-formulier POInkomend (+ toevoegen/aanpassen, subformulier PO_Payments, rapport Payments_due) →
  `Pages/PoKlanten.razor` (/financien/po-klant, tabbladen PO's en Facturatie-agenda), `POKlantVenster.razor`,
  `IPOKlantRepository`, `Models/POKlant.cs`. Tabellen `PO_Inkomend` en `Payments`; documenten in FileStore
  met StoreType 20. De pagina heet niet `POKlant.razor`: dat botst met het model.
- Termijnen worden bijgewerkt in plaats van (zoals Access) gewist en opnieuw neergezet, zodat ids en
  gekoppelde facturen blijven; een termijn met factuur kan niet weg, een PO met zo'n termijn ook niet.
- "＋ Factuur" bij een termijn opent `VerkoopFactuurVenster` met een `FactuurVoorstel` (BV, klant, PO, regel);
  na opslaan (`Bewaard`) worden InvoiceID, Invoiced = -1, datum en Checked_invoiced gezet. Access maakte de
  factuur direct en koppelde hem nooit. "Koppel…" kiest een bestaande factuur van de klant.
- Niet overgenomen: PO_Offertes (tabel leeg, Access sloeg ze nooit op), scannen (WIA), plakken via de
  Verkenner, de knop "Vul summaryWorkorders". "Niet volledig gefactureerd" had in Access geen code; nu een vinkje.

## Bezoekverslagen (nieuw, okt 2026)
- Geen Access-voorganger. Schema in `Bezoekverslagen_MariaDB.sql` (tabellen Bezoekverslagen, BezoekDeelnemers,
  BezoekActies; FileStoreType 330). Zonder die tabellen meldt het scherm dat het script nog moet draaien.
- `Pages/Bezoekverslagen.razor` (/relaties/bezoekverslagen, /{id} opent een verslag, ?relatie=123 een nieuw
  verslag), `BezoekVenster.razor`, `IBezoekRepository`, `Models/Bezoek.cs`. Tabblad "Bezoeken" in Relaties
  (datum + titel, linkt naar het verslag).
- Deelnemer = collega (WerknemerID), contactpersoon van de relatie (ContactID) of een losse naam.
- Vertrouwelijk: alleen maker, collega's die erbij waren en Directie — gefilterd in elke query (`Zichtbaar`).
  Bewerken: maker, deelnemende collega's, Directie; wissen: maker en Directie.
- Foto's: "Foto maken" (`capture="environment"`, opent op een telefoon de camera) en bestanden; bij een nieuw
  verslag pas geüpload na de eerste keer opslaan.

## Migratie Offertes (okt 2026, in fasen)
- Analyse: `..\Offertes_analyse.md` (datamodel, werkstromen, berekeningen, PDF-opbouw, 17 vragen).
  Besluiten gebruiker (13-10-2026): 4 fasen; mailen als Gmail-concept (zoals facturen); de dubbele klantkorting
  bij methode Standaard/Vast herstellen (korting één keer); iedereen met offerterecht (= werknemerskoppeling)
  mag Afgewezen/Opdracht zetten, ook na aanbieden; terug naar Aanmaken alleen Directie.
- **Fase 1 klaar**: `Pages/OffertesPagina.razor` (/projecten/offertes, /{id}), `IOfferteRepository`,
  `Models/Offerte.cs`. Per project of zoeken; tabs Algemeen, Voorwaarden (keuzelijsten per taal met
  "toevoegen aan lijst", disclaimer kiezen/bewaren), Aantekeningen; nieuw (nummer = max+1 in het project, ook
  gewiste, met `FOR UPDATE`; tarieven van de BV overnemen), zacht wissen, status. Laatst gekozen offerte in
  localStorage (`mde-laatste-offerte`). Totalen in `IOfferteRepository` (consts `Totaal*`) = zelfde als
  `@OfferteTotaal` (0 verschillen getoetst); de kortingsfix hoort daar in fase 2.
- **Fase 2 klaar**: `Components/OfferteRegelsTab.razor` (tabs Uren, Materiaal, Overigen, Categorieën, Tarieven;
  elke wijziging meteen opgeslagen zoals Access, daarna `TotalenVerversen` in de pagina) en
  `Services/IOfferteRepository.Regels.cs` (partial). Elke schrijfactie checkt in dezelfde query `OpenOfferte`
  (status ≤ 1). Categorie wissen = regels zonder categorie; tarief wissen geweigerd als het gebruikt wordt.
  "Standaardtarieven van de BV ophalen": ontbrekende toevoegen + per afwijkend tarief vragen (Access-gedrag).
  Kopiëren in één transactie met id-koppeling (Access koppelde op naam/afkorting en raakte de hele tabel);
  taal gaat altijd mee. Materiaal: prijs en korting % direct te bewerken, regeltotaal = aantal × prijs × (1 − korting),
  dus de korting telt één keer. De ~20 oude Access-regels (methode Standaard/Vast mét korting) waar de korting al
  in de prijs zit, blijven zoals ze zijn (besluit: bestaande offertes ongemoeid). Fase 3 moet bij Standaard/Vast
  de prijs **vóór** klantkorting opslaan, zodat de korting ook daar één keer telt.
- **Fase 3 klaar**: `OfferteArtikelZoeker.razor` (via `IArtikelRepository.ZoekAsync` + `ArtikelPrijzenAsync`;
  kiezen = Access-gedrag: code, omschrijving, verkoopprijs project, methode Standaard, korting 0),
  `OffertePrijsVenster.razor` + `IOfferteRepository.Prijzen.cs` (duurste leverancier zoals `Artikel_MaxInkoopprijs`,
  inkoop = bruto × (1 − lev.korting); opslag uit `General_settings.ToeslagInkoopVerkoop`, niet bewaard bij een
  artikel; zonder artikel kostprijs/opslag in `InkoopprijsNonMDE`/`ToeslagNonMDE`). **Prijs = vóór klantkorting**
  (`OffertePrijs.Prijs`); de korting staat alleen in het regeltotaal. Winst tonen (intern, Access-rapport
  OfferteMaterialenWinst): kostprijs = VastgesteldeKostprijs of anders InkoopprijsNonMDE.
  Getoetst: artikel 42524 → inkoop 255,15, standaard 364,86 = verkoopprijs project.
- **Fase 4 klaar**: `OffertePdfService` (HTML zoals de factuur-PDF, Edge via `FactuurPdfService.NaarPdfAsync`,
  logo/kleur/regels per BV via `FactuurPdfService.VulAfzender`, nu public), `IOfferteRepository.Pdf.cs`,
  `OfferteVersturenVenster.razor` (knop "📄 PDF en versturen…"). Klaarzetten = PDF naar
  `Offertes:Map\<jaar>\<BV>\<OfferteNr>.PDF` + FileStore (StoreType 8, MasterID = ProjectID) + **Gmail-concept**
  (`MailService.MaakConceptAsync`, POST /drafts; valt onder gmail.modify); daarna knop "Verstuurd" =
  GemaildOp/Door + status Aangeboden (Afgewezen/Opdracht blijven staan). Paden uit Access met `Z:` worden
  `Offertes:Netwerkschijf` (`\\172.16.1.4\data`); handtekening = `Offertes:Handtekeningen\<werknemer-id>.PNG`.
  Ondertekenaar = wie verstuurt (zoals Access), BV-naam nu die van het project (Access: vast "MDE Automation B.V.").
  Vertaald (Access niet): t.a.v./Attn., Totaal materiaal, akkoordtekst. Datum = vandaag (zoals Access).
  Getoetst met een testprogramma (scratchpad `offertetoets`): PDF's van 984 en 991 bekeken. Niet getest: het
  Gmail-concept, de filestore en "Verstuurd" (vragen het token en schrijfrechten van de gebruiker). Fase 4: PDF (HTML zoals `FactuurPdfService`), FileStore StoreType 8
  (MasterID = ProjectID), Gmail-concept, status Aangeboden.

## Migratie Artikel-samenstellingen (okt 2026)
- Access ArtikelSamenstellingen (+ _Open, _Nieuw, _Details) → `Pages/ArtikelSamenstellingen.razor`
  (/artikelen/samenstellingen, /{id}), `ISamenstellingRepository` (lijst, hele boom in één keer uit
  ArtikelSamenstelling, ~1.250 regels; kringlopen en >12 niveaus afgebroken; kostprijs samenstelling = som onderdelen).
  Wijzigen via `IArtikelRepository` (zelfde als Artikelen ▸ Samenstelling); rechten Inkoop/Beheer/Directie.
- Boomsleutel = pad van regel-ids ("w/12/34"): een onderdeel kan meerdere keren in dezelfde boom staan.
- Wijzigen/toevoegen/wissen in een onderliggende samenstelling die elders ook gebruikt wordt: eerst waarschuwen (Access).
- Niet overgenomen: Inventor-import (InventorImportAssy); geïmporteerde regels staan wel vet.
- Opgelost in `SamenstellingTak`: inspringen gebruikte de Nederlandse komma in CSS ("1,3rem") en werkte dus niet;
  nu `FormattableString.Invariant`. Let op dit patroon bij andere `style=` met getallen.

## Voorraad: lokaties en dragers (okt 2026)

Nieuwe module **Voorraad** in het menu (groepen Lokaties, Voorraad, Rapporten; de oude groep Voorraad onder
Artikelen is daarheen verhuisd). Recht om te wijzigen: `Voorraadbeheer` of `Directie`; bekijken mag iedereen.

- **Lokatiestructuur** (`/voorraad/lokatiestructuur`, Access `LocationChilds` "Lokatiestruktuur"): lokatietypes
  (`LocationTypes`) met hun vinkjes, en welke types eronder mogen (`LocationChilds`). Rechts de hele structuur als
  boom. Regels in `LocationChilds` die naar een niet-bestaand type wijzen (in okt 2026: 7 stuks, types 6/10/11/14)
  staan apart om op te ruimen. Wissen van een type kan alleen zonder lokaties en zonder regels (Access keek alleen
  naar de regels). Systeemtypes (Wees) zijn niet te wijzigen.
- **Dragers** (`/voorraad/dragers`, `/{id}`, Access `LocationDragers` + subformulieren, `locationdragerAanmaken`,
  `LocationDragersPrintRange`, `LocationDragerVerplaatsen`): lijst met filters type/inhoud/met voorraad, details
  (omschrijving, opmerking, soort inhoud, werkorder via `WerkorderKiezer`), globale inhoud (`LocationContents`) en
  de artikelen die er volgens `VoorraadMutaties` op liggen. Aanmaken = N stuks met doorlopend `Index` per type, in
  Wees (`LocationID` 10), zoals Access. Labels: Dymo klein label met barcode `@L` + 8 cijfers en de naam
  (`LabelService.LokatieLabelXml`), zet `PrintedAt`. Scannen: de handscanner typt de code in het zoekvak + Enter.
- **Verplaatsen** (`Components/LokatieKiezer.razor`): boom met alleen toegestane voorraadplekken (volgens
  `LocationChilds`, plus Wees); vinkje "ook niet-toegestane" voor als de structuur onvolledig is. Kan niet onder
  zichzelf.
- **Fouten gevonden in Access**: `LocationDragerVerplaatsenBevestiging` sloot alleen het venster en wijzigde
  `ParentLocationID` niet, daarom stonden alle 261 dragers in Wees. `AantalItems` telde ook artikelen die op 0
  staan; hier alleen voorraad <> 0.
- Namen en paden: `LokatieBoom` (Models/Lokatie.cs) leest alle lokaties in het geheugen (ca. 400) en maakt
  `Naam` (= view `LocationNames`) en `Pad` (= VBA `LocationPath`). Access' `MoveWezen` (wezen naar Wees) draait
  hier niet; in okt 2026 waren er geen wezen.
- **Artikelvoorraad** (`/voorraad/artikelen`, `/{id}`, `?lokatie=`; Access `ArtikelInVoorraad` met
  `ArtikelInboeken`, `ArtikelUitboeken`, `ArtikelVerplaatsen`): `Services/IVoorraadRepository.cs`. Stand = som van
  `VoorraadMutaties` per artikel/plek/status, **alle** mutaties met een `LocationID`. Boeken als event 2 (HAND), in
  een transactie met `FOR UPDATE` en controle dat er genoeg ligt. Uitboeken met werkorder schrijft ook
  `ProjectMaterials` (import 1, vrijgegeven) en `ProjectMaterialsDelivered`, zoals Access. Verplaatsen = twee
  mutaties; "bij een persoon" maakt zo nodig de persoonlijke lokatie onder Werknemer (1065, type 20; Access
  `AddLocationPerson`). Corrigeren (telling) alleen met `Voorraadbeheer`/`Directie`; boeken mag iedereen (Access had
  geen rechten). Scannen in het zoekvak: `MDE123`/artikelnr/EAN opent het artikel, `@L…` filtert op die plek.
  `LokatieKiezer` met `VoorArtikel=true`: elke voorraadlokatie behalve Wees en systeemlokaties.
- **Fouten in Access (artikelvoorraad)**: de stand sloot mutaties met een werkorder uit, dus uitgeboekt naar een
  project bleef op voorraad staan (okt 2026: 232 posities, 1001 stuks tegen 466 echt; met alle mutaties is geen
  positie negatief). "Artikel aanpassen" opende het niet-bestaande formulier `VoorraadAanpassen`. Uitboeken zonder
  werkorder maakte projectmateriaal zonder werkorder (362 regels in `ProjectMaterials` met `WerkorderID` NULL).
  Plekken werden op naam (`LocationNames.Lokatie`) teruggezocht.
- Nog niet overgezet: `LocationTreeview` (lokaties zelf beheren, `LocationToevoegen`), `Lokaties`,
  `VoorraadPerMagazijn` (deels: plekfilter en Dragers), `VoorraadOrders`, `MateriaalInboeken`, `Report_VoorraadStand`.
- Niet getest: alle schrijfacties (aanmaken, wijzigen, verplaatsen, inhoud, types, in-/uitboeken, corrigeren) en het printen.

## Projecten ▸ Project uren overzicht (18-12-2026, punt van Arjen)

Het Access-scherm "Uren overzicht" (klant, project, werkorder, werknemer) een laag dieper: per werkorder, om een
urenoverzicht naar een klant te sturen. De tegel bestond al zonder scherm; nu `/projecten/urenoverzicht`.
- `Services/UrenOverzicht.cs` (singleton, alleen lezen): `WerkordersAsync(projectId)` en `RegelsAsync(projectId)` uit
  `Uren` + `Workorders` + `Projects` + `Werknemers` + `Tariefsoort` (uurtype). Regels met `GeneratedByRule` tellen niet mee,
  zoals op het scherm Service. Geen bedragen. Klant en project kiezen via `IServiceRepository` (zoeken op klantnaam of
  projectnummer).
- `Components/Pages/UrenOverzichtPagina.razor`: alle regels van het project worden een keer gelezen; werkorders aan/uit,
  werknemer en periode filtert het scherm zelf. Per werkorder een kopregel met subtotaal, onderaan het totaal.
  "Kopiëren voor Excel" = tekst met tabs via `mdeKopieer`; "Afdrukken" = `window.print` (de keuzes en de balk hebben
  `.uo-geenprint`).
- Iedereen die is aangemeld ziet het (in Access ook, en Service toont de uren per werknemer al).
- **Getoetst** (18-12, lokaal tegen de echte database, alleen lezen): Weyers, project 225065, filter Arjen Dalebout geeft
  57 regels en 142,08 uur, gelijk aan het Access-scherm (142,08333), met dezelfde laatste regels en tijden; subtotalen
  per werkorder (-03 45,08 en -04 97). **Niet getoetst**: Kopiëren voor Excel, Afdrukken, het periodefilter en het
  donkere thema. De kolommen `StartTijd`/`Eindtijd` worden als TIME of DATETIME gelezen (`Tijd`).

## Service ▸ Storingen: het storingslog (18-12-2026)

Stefan leverde een losse app aan (`MDE-Storingslog-source.zip`: .NET 10, EF Core 9 met Pomelo, MudBlazor, eigen tabellen
voor klanten, machines en medewerkers, geen aanmelding). Besluit Peter: **niet inhangen maar nabouwen** in de stijl van
deze app, leeg beginnen, merken uit de merkenlijst van Artikelen, iedereen mag erbij, en een melding van het scherm
Service komt ook in het log. De zip zelf staat niet in de repo.

- **Menu**: Service loopt sinds 18-12 via een tegelpagina (`module/service`): "Wie werkte eraan?" (`/service`, adres
  ongewijzigd) en "Storingen" (`/service/storingen`). Een functie erbij = een `MenuItem` in `Services/Menu.cs`.
- **Database**: `Storingen_MariaDB.sql` (door Peter te draaien; zonder script meldt de pagina dat het log niet is
  ingericht). Tabellen `Storingen`, `StoringActies`, `StoringOnderdelen`, `StoringOnderdeelSoorten`; FULLTEXT op
  `Storingen (Titel, Probleem, Oplossing)` en `StoringActies (Omschrijving)`; filestore-soorten 347 (bij het probleem)
  en 348 (bij de oplossing), MasterID = StoringID.
- **Bestaande gegevens in plaats van Stefans stamtabellen**: klant = `RelatieID` (zoeken via `IRelatieRepository`),
  machine = `ProductID` uit `Producten` van die klant (`Storingslog.MachinesVanKlantAsync`) of vrije tekst,
  contactpersoon = een contactpersoon van de relatie of vrije tekst (keuze van mij; Peter antwoordde niet op die vraag),
  behandelaar = een werknemer, merk = `MerkKiezer`, project optioneel. Klantnaam, machine, contactpersoon en merknaam
  staan er **ook als tekst** bij: een oude storing blijft leesbaar en het zoekvak doorzoekt ze zonder joins op tabellen
  met wisselende kolomnamen.
- **`Services/Storingslog.cs`** (singleton, met `Storingen:Geheugen` voor lokaal testen): `ZoekAsync`, `StoringAsync`,
  `BewaarAsync` (statuswissel en andere behandelaar komen vanzelf op de tijdlijn; afsluitdatum volgt de status),
  `ActieToevoegenAsync`, onderdelen (`OnderdeelToevoegenAsync` maakt een onbekende soort aan; één schrijfwijze per soort
  via `Genormaliseerd`), `EerderBijMachineAsync` (voorstellen), documenten via `FilestoreService`.
- **Zoeken** (regels van Stefan, anders uitgewerkt): de tekst wordt gesplitst op alles wat geen letter of cijfer is
  ("MP-200" = "mp" + "200"); elk woord moet ergens staan: full-text `+woord*` in titel, probleem, oplossing of een actie
  (woorden korter dan 3 tekens zoals "E5" via LIKE, vanwege `innodb_ft_min_token_size`), of LIKE in klant, machine,
  contactpersoon, soort, merk of typenummer; een getal mag het nummer van de storing zijn. Anders dan bij Stefan zitten
  klant en machine dus in de vrije tekst, en tellen onderdelen per woord. De kolommen in `MATCH(...)` moeten precies die
  van de index zijn.
- **Scherm** `Components/Pages/StoringenPagina.razor`: lijst (standaard de open storingen; filters status, behandelaar,
  soort), `?nieuw=1` (intake zonder oplossing), `?storing=n` (detail: melding, tijdlijn, onderdelen met "n eerder",
  documenten, andere storingen van dezelfde machine of klant), `?zoek=tekst`. Kop en teksten bewaar je met Opslaan;
  acties, onderdelen en documenten gaan meteen. Stijlen `.st-…` in `app.css` (statuskleuren `.sts-<code>`, want
  `.st-bezig` bestond al).
- **Service.razor**: na doorzetten per mail of "alleen opslaan" maakt `ZetInStoringslog` ook een storing (beller =
  contactpersoon, één ontvanger = behandelaar, wie hem kreeg op de tijdlijn). De bestaande Servicemeldingen blijven
  zoals ze waren; mislukt het log, dan gaat het doorzetten gewoon door.
- **Niet overgenomen**: beheerschermen voor soorten (hernoemen kan alleen in de database), "bedoelde je"-suggesties
  bij bijna gelijke namen, en verwijderen van een storing of een actie.
- **Getoetst** (18-12, lokaal met `Storingen__Geheugen=true`, in de browser): klant zoeken (echte relatielijst, alleen
  lezen), storing aanmaken, actie, onderdeel, status naar Opgelost met tijdlijnregel en afsluitdatum, lijst en zoeken
  ("E5 MP-200 kn04h" vindt, onzin niet), donker thema. **Niet getoetst**: alle SQL (het script, het zoeken met
  full-text, opslaan) want de tabellen bestaan nog niet; documenten uploaden en openen; contactpersonen en exemplaren
  van een echte klant; de koppeling vanuit Service.razor.

## Wiki: API voor Claude (18-12-2026)

Wens gebruiker: "een API zodat wiki's toegevoegd kunnen worden". `Services/WikiBuitenApi.cs` (`MapWikiApi`, groep
`/api/wiki`), uitleg voor de gebruiker in `Wiki-API.md`, skill voor Claude in `Skills/mde-wiki/SKILL.md`.

- **Zelfde sleutel als het Activity board**: kop `X-Sleutel`, config `ActivityBoardApi:Sleutels`. De controle (404 zonder
  sleutels, 401, 503 tijdens het aftellen naar een nieuwe versie) is uit `ActivityBoardApi.Met` gehaald naar
  `ActivityBoardApi.SleutelpoortAsync`, die beide API's gebruiken; `Body` en `Heeft` zijn daar `internal` geworden.
  Wie de werknemer is en of hij in dienst is komt uit `IActivityBoardRepository.GetPersonenAsync`.
- **Adressen**: `GET /` (uitleg, wie ben ik), `GET|POST /ruimtes`, `GET /ruimtes/{id}`, `GET /zoek?q=`,
  `GET /artikelen/{id}`, `POST /artikelen`, `PATCH /artikelen/{id}`, `POST /artikelen/{id}/bijlagen?naam=` (de inhoud van
  het verzoek is het bestand, hoogstens 25 MB), `GET /bijlagen/{id}`.
- **Regels**: een ruimte geef je op nummer, naam (als die een keer voorkomt) of pad ("Mechanica / InventorTools").
  Dezelfde titel in dezelfde ruimte = 409 met het nummer van het bestaande artikel; in een andere ruimte = gewoon maken
  met een `letOp` (`[[Titel]]` wijst naar het oudste). PATCH wijzigt alleen wat is meegegeven; met `versie` erbij geeft een
  verouderde versie 409. Alleen een andere ruimte = verplaatsen zonder nieuwe versie (zoals slepen). Een bestaande naam
  bij `POST /ruimtes` komt terug met `bestond: true`. Alles gaat via `Wiki` (dus versies en de filestore zoals het scherm).
- **Bewust niet**: inactief zetten of terughalen, bijlage wissen, versie terugzetten, ruimtes hernoemen, verplaatsen of wissen.
- **Downloads** (achter de aanmelding): `/tools/wiki-api/uitleg` en `/tools/wiki-api/skill` (zip); links op Werknemers ▸
  tabblad API-sleutel. `Wiki-API.md` gaat via het csproj mee naar de publish-map, de skill via `Skills\**`.
- **Getoetst** (18-12, lokaal met `Wiki__Geheugen=true` en een proefsleutel): alle adressen, de foutpaden (401, 400, 404,
  409), UTF-8, bijlage heen en terug, en dat `/api/activityboard` nog werkt. **Niet getoetst**: tegen de echte database
  en filestore (schrijven), het veld `project`, de 503 tijdens onderhoud, en de skill in Claude zelf.
- Let op bij proberen met curl in Git Bash: een é op de opdrachtregel gaat als één byte weg en de API weigert dat (400);
  stuur de inhoud uit een bestand (`--data-binary @bestand`).

## Omroep: stem van Amazon Polly (18-12-2026)

Wens Peter: een vrouwelijke Vlaamse stem voor de omroep. Windows heeft die niet (nl-BE alleen Bart), dus toch Polly
(op 13-11 voorgesteld en toen niet gekozen).

- **`Services/PollyStem.cs`**: `POST https://polly.<regio>.amazonaws.com/v1/speech` (pcm, 16 kHz), ondertekend met
  `SigV4` uit BedrockClient.cs (dienst `polly`), geen AWS-pakket. `NaarHertz` rekent om naar 22,05 kHz.
  Instellingen `Omroep:Polly` (`Stem` leeg = uit, `Engine` neural, `Regio` eu-central-1, `AccessKey`/`SecretKey`
  leeg = de IAM-sleutels van Bedrock; een Bedrock API-sleutel werkt niet voor Polly).
- **`OmroepService.SpreekAsync`**: Polly als die aan staat, bij elke fout de Windows-stem (logregel), zodat een
  tijdmelding altijd klinkt. `MaakGeluidAsync(tekst, toon)` maakt het geluid en geeft de code en de gebruikte stem.
- **Scherm**: regel met de stem, en knop **Beluisteren** (`<audio>` op `omroep/geluid/<code>.wav`): alleen op de
  eigen computer, niets op de speakers; de melding zegt welke stem het werd en waarom Polly niet lukte.
- **Getest 18-12 lokaal** (`Omroep__Polly__Stem=Lisa`): de ondertekening klopt (AWS herkent de gebruiker), maar de
  IAM-gebruiker van Bedrock had het recht `polly:SynthesizeSpeech` nog niet (403); de terugval op Frank werkte
  (geluid van 6,3 s via Beluisteren). **Lisa zelf is dus nog niet gehoord.** Niet op de speakers geprobeerd.
- **Aanzetten op de server**: het recht toevoegen in IAM en `"Omroep": { "Polly": { "Stem": "Lisa" } }` in appsettings.

## Omroep op de Sonos-speakers (13-11-2026)

Wens gebruiker: een gesproken tekst op alle Sonos-speakers; vrijdag 9:00 "Hebben jullie allemaal een broodje
besteld?", een tabel met meer meldingen op vaste tijden, en vanaf het beheerscherm direct omroepen (PA). Besluiten
(gevraagd): de stem is de **Windows-stem op de server** (niets verlaat het netwerk; Amazon Polly is voorgesteld, niet
gekozen); geluidsproef alleen op Edwin&Peter, zacht.

- **Stem** (`Services/WindowsStem.cs`): de Nederlandse stem (Microsoft Frank) is een OneCore-stem; System.Speech ziet
  die niet. De oude SAPI-COM-objecten wel, als je `SpObjectTokenCategory.SetId` de categorie
  `HKLM\SOFTWARE\Microsoft\Speech_OneCore\Voices` geeft. Late binding (`Type.GetTypeFromProgID`, `InvokeMember`; Voice
  en AudioOutputStream zijn putref), op een eigen STA-draad, naar een `SpMemoryStream` (22,05 kHz, 16 bit, mono).
  Kiest `Omroep:Stem` (stukje van de naam) of de eerste Nederlandse (taalcode 413/813). **De stem moet op de server
  staan** (Instellingen ▸ Tijd en taal ▸ Spraak ▸ Stemmen toevoegen ▸ Nederlands); het beheerscherm zegt welke stem
  gevonden is.
- **Afspelen**: `SonosService.MeldingAsync` = Sonos "audioClip" van de lokale API (`https://<speaker>:1443/api/v1/
  players/<uuid>/audioClip`, kop `X-Sonos-Api-Key` met de algemeen bekende sleutel, zelf ondertekend certificaat dus
  een eigen HttpClient zonder certificaatcontrole, alleen voor adressen uit de speakerlijst). `clipType` CUSTOM met
  `streamUrl` en `volume`: de muziek gaat zachter en daarna vanzelf verder. Per zichtbare speaker (van een stereopaar
  dus alleen de hoofdspeaker). Nagevraagd 13-11 (`/players/local/info`, capability AUDIO_CLIP): alle vijf toen bekende
  speakers kunnen het; er is intussen een zesde ("WP elektrisch").
- **`Services/OmroepService.cs`**: `Wav` (kop, stilte, ding-dong van twee uitstervende tonen), `OmroepGeluid`
  (het bestand een kwartier op `/omroep/geluid/<code>.wav`, **zonder inloggen**: een speaker kan niet aanmelden; de
  code is willekeurig), `OmroepService.OmroepAsync(tekst, speakers, volume, toon, door)` (logt wie wat omriep) en
  `OmroepWaker` (BackgroundService, elke 15 s; `OmroepRegels.MoetNu`: dag, tijd bereikt en hooguit 10 minuten geleden,
  vandaag nog niet gedaan; zet `LaatstGedaan` vóór het omroepen). **In Development staat de tijdklok uit**
  (`Omroep:Aan`). Het adres waar de speaker het geluid haalt: `Omroep:Adres`, anders zelf bepaald (eigen IP-adres op de
  route naar de speaker + de poort waarop de app luistert). **De speakers moeten die poort op de server kunnen
  bereiken** (firewall); anders `Omroep:Adres` invullen.
- **Tabel `OmroepMeldingen`** (**`Omroep_MariaDB.sql`, zelf draaien**; zet de vrijdagmelding van 9:00 er meteen in):
  Tekst, Dagen ('5' = vrijdag, '12345' = werkdagen), Tijd, Speakers (uuid's; leeg = alle), Volume (leeg = standaard,
  `Omroep:Volume` 25), Toon, Actief, LaatstGedaan/LaatsteUitkomst. `Services/IOmroepRepository.cs` (Geen / MySql).
- **Pagina `Components/Pages/Omroep.razor`** (`/beheer/omroep`, menu Beheer ▸ Instellingen ▸ Omroep (Sonos); Beheer of
  Directie): boven **Nu omroepen** (tekst, speakers als knopjes, volume, toon vooraf; werkt ook zonder tabel), onder
  **Op vaste tijden** (per regel aan/uit, dagen, tijd, tekst, speakers, volume, toon, ▶ proef, ✕; elke wijziging direct
  opgeslagen; een nieuwe regel begint uit).
- Getest: `d25toets` (tijdregels, taalcodes, de stem maakt op de ontwikkel-pc een WAV van 9,6 s; alles ok); de pagina
  lokaal bekeken met voorbeeldregels; de meldingsfunctie zelf met de ingebouwde Sonos-toon op Edwin&Peter (de speaker
  antwoordde 200). **Niet getest**: de hele keten met onze eigen WAV (de test-app mocht niet op het netwerk gezet
  worden, dus de speaker kon het geluid niet ophalen), of de stem op de server staat en in de Windows-service werkt,
  of de speakers poort 5010 op de server bereiken, de tijdklok, het opslaan in de tabel, en hoe een stereopaar klinkt.

## Kabelconfigurator (13-11-2026)

Tools ▸ Kabelconfigurator (`Components/Pages/Kabelconfigurator.razor`, wens gebruiker 13-11-2026): een kabel op maat
samenstellen voor de kabelleverancier LDZY (DongGuan LDZY Electronics). Eerste proefopzet; vervangt de placeholder van
eerder die dag. Besluit gebruiker: in de webapp (niet in de Inventor-add-in), omdat bestellen, artikelen en de filestore
hier zitten.
- **Model** `Models/Kabel.cs`: `KabelSpec` (naam, aantal, lengte ± tolerantie, draad: type/AWG/opbouw/afscherming/OD/
  mantelkleur, `P1`/`P2` als `KabelEind` — connector: familie, steek, pinnen, housing, terminal; of open eind: strip,
  afwerking; elk met krimpkous — `Aders` (kleur, pin P1, pin P2, paar), `Eisen` (Engels), opmerkingen).
  `KabelSpec.Voorbeeld()` is de kabel die LDZY al levert (hun tekening W2464-08-G020007): UL2464 28AWG 4 paar
  folie+vlecht, OD 4,2, 2x housing 5040510801 (Molex Pico-Lock 1,5 mm, 8P; de proefopzet noemde hem per abuis Micro-Lock Plus), terminals 5040520098, rode krimpkous
  25 mm op 25 mm van de connector, 1:1, kleuren wit/zwart/groen/zwart/rood/zwart/geel/zwart. `Leeg()` = 2 aders, P2 open.
- **Nummer** `KabelNummer`: het schema van LDZY `W` `2464` `-08` `-G` `0200` `07` = categorie, draadtype (de cijfers uit
  DraadType), pinnen (hoogste van beide kanten), steekletter (A 0,5 … P 5,08 in `Steken`; `?` bij een steek buiten de
  tabel, `X` zonder connector), lengte (4 cijfers), volgnummer (geeft LDZY zelf; 0 = `xx`). P1 bepaalt de steek, tenzij
  alleen P2 een connector is.
- **Tekening** `Services/KabelTekening.cs`: SVG 1400x900 in de opmaak van LDZY, Engels: schets (schematisch, niet op
  schaal) met maten in magenta en aders in kleur (met een grijs randje, anders is wit onzichtbaar), Wiring Table (kruis =
  getwist paar, NC = niet aangesloten), Bill of Materials (housing/terminal één regel als beide kanten gelijk zijn;
  terminals = aangesloten pinnen), Requirements, uitleg van het nummer, Order information, titelblok (CUSTOMER MDE
  Automation, SUPPLIER LDZY, PART NO, TITLE, UNIT/SCALE/REV/SHEET). Staat in een .cs omdat de letterlijke SVG-tekst-tag
  niet in een .razor-@code mag. `SpecTekst` = dezelfde inhoud als platte tekst (knop Spec kopiëren).
- **Opslag** `Services/IKabelRepository.cs`, tabel `Kabelconfiguraties` (`Kabelconfiguraties_MariaDB.sql`, op verzoek
  van de gebruiker op 13-11-2026 op de database gedraaid): de spec als JSON (camelCase, enums als tekst) met naam en LDZY-nummer ernaast; `TabelAanwezigAsync` zoals
  Omroep. Zonder tabel werkt het scherm, alleen Opslaan niet (knop uit, uitleg in de kaart). Kolom `ArtikelID` staat er
  alvast voor een koppeling met Artikelen (nog niet gebruikt).
- **Scherm**: kaarten links (Opgeslagen kabels, Kabel, Draad, P1, P2, Bedrading, Eisen en opmerkingen), tekening rechts
  (sticky; onder 1100 px eronder). De SVG wordt bij elke render opnieuw gemaakt (`Svg`), dus elke wijziging is meteen te
  zien. Knoppen 1:1, Omgekeerd, Paren, Geen paren, aantal aders, ✕ per ader. Buitendiameter met `@bind:culture`
  invariant (de app draait nl-NL, een number-input wil een punt). Steek is een keuzelijst van letters (`ZetSteek`).
- **wwwroot/kabel.js** (`mdeKabel`): `afdrukken` zet de SVG in een onzichtbaar iframe en roept daar `print()` (A4
  liggend; Opslaan als PDF) — een iframe en geen `window.open`, want dat blokkeerde de pop-upblokkering in de test.
  `download` = SVG-bestand "<nummer> <naam>.svg". `kopieer` = klembord; lukt dat niet (geen klembordtoegang), dan toont
  het scherm de tekst in een tekstvak om zelf te kopiëren.
- **Getest** (lokaal, 13-11-2026): bouwt, scherm en tekening in de browser bekeken (ook op 2x), tekening volgt het
  formulier (P1/P2 open eind, Omgekeerd), opslaan en weer laden met de echte tabel (de voorbeeldkabel staat erin als
  KabelID 1, GemaaktDoor NULL want lokaal niet ingelogd). **Niet getest**: de printdialoog uit het iframe en het
  klembord in een gewone browser (in de ingebouwde browser faalt het klembord: venster zonder focus), de SVG-download,
  Kopie en Verwijderen. Gebouwd door een tweede Claude-sessie als proef en later op 13-11 overgenomen door de hoofdsessie:
  daarna opnieuw gebouwd, het scherm licht en donker bekeken (de tekening blijft wit), en Verwijderen vraagt nu met de
  bevestigvraag van de app (`mdeBevestig`). Bron van het voorbeeld en het nummerschema: de LDZY-tekening
  W2464-08-G020007 (PDF, 22-07-2026, rev A; stond in Downloads van de gebruiker, niet in de repo).
- **Opslaan: bijwerken of als nieuwe** (melding gebruiker 13-11: "opslaan werkt anders dan ik verwacht"; in de tabel
  stond maar één kabel, telkens bijgewerkt). De ene knop Opslaan deed een UPDATE zodra de kabel een Id had, ook als de
  gebruiker er intussen een andere kabel van had gemaakt. Nu `Bewaar(nieuw)`: zonder Id alleen **Opslaan als nieuwe
  kabel**; met Id **Wijzigingen opslaan** (UPDATE) en **＋ Opslaan als nieuwe kabel** (Id naar 0, INSERT). Een nieuwe kabel
  moet een naam hebben die nog niet bestaat (melding, niets opgeslagen). De kaart Opgeslagen kabels zegt hoeveel er
  staan en legt de twee knoppen uit. **Niet getest**: het opslaan zelf (schrijft naar de database).
- **Tekening als PDF** (wens gebruiker, later op 13-11: "liever PDF; SVG en Afdrukken kunnen weg"): één knop **⬇ PDF**.
  `DownloadPdf` zet de SVG (met het logo als data-URI, `SvgLos`) in een HTML-pagina A4 liggend, laat
  `FactuurPdfService.NaarPdfAsync` (Edge) er een PDF van maken en geeft die als download
  (`mdeKabel.downloadBestand` in wwwroot/kabel.js; `afdrukken` en de SVG-download zijn daar weg). Bestandsnaam = eigen
  nummer + naam + .pdf.
- **Artikelnummer aanmaken voor een kabel** (wens gebruiker, later op 13-11): knop in de kaart Kabel (uit als er al
  een eigen nummer staat) opent een tussenvenster in de opzet van Artikel toevoegen bij Artikelen: Artikelcode MDE
  (voorstel: de naam van de kabel), Omschrijving NL (voorstel uit de kabel, `OmschrijvingNl`), Merk (`MerkKiezer`),
  Fabrikantcode en Artikelgroep (`GroepenKiezer`). **Artikel aanmaken** = `IArtikelRepository.NieuwArtikelAsync`
  (weigert een code die al bestaat); het nieuwe ArtikelID komt in `KabelSpec.ArtikelId` en `EigenNummer` en dus als MDE
  PART NO op de tekening. Een al opgeslagen kabel wordt meteen bijgewerkt (`ArtikelID` staat nu ook in de kolom van
  `Kabelconfiguraties`); een nieuwe kabel moet nog opgeslagen worden (melding). Link "Artikel #n openen ↗" =
  `artikelen?nr=<id>`. Een kopie van een kabel krijgt geen nummer mee. Net als bij Artikelen geen apart recht voor
  aanmaken. **Niet getest**: het aanmaken zelf (schrijft naar Artikelen); het venster en de voorstellen wel bekeken.
- **Aanvraagkader van MDE, zonder leverancier** (wens gebruiker, later op 13-11: "supplier data kan weg, we willen deze
  formulieren ook elders kunnen aanvragen"). Van de tekening af: SUPPLIER DongGuan LDZY, PART NO volgens LDZY en het blok
  "Part number (LDZY scheme)". Erop: titelblok met het MDE-logo, naam, adres en website, DOCUMENT "Cable assembly
  specification · request for quotation", **MDE PART NO** (Eigen artikelnummer, anders t.b.d.) en als TITLE onze naam
  van de kabel plus de technische titel. Eisen staan nu rechts (waar de nummeruitleg stond), bestelgegevens eronder.
  `KabelTekening.Maak(..., logo)`: op het scherm `logo-mde.png` als adres, voor afdrukken en het SVG-bestand een
  data-URI (`SvgLos`, het bestand staat dan op zichzelf). Spec-tekst en bestandsnaam ook zonder LDZY. In het scherm:
  kop toont het MDE-nummer, de keuzelijst Steek toont millimeters (geen LDZY-letters meer), de velden Leverancier en
  Volgnummer zijn uit de kaart Kabel; het nummer volgens het schema van LDZY (`KabelNummer`) staat alleen nog ter info
  in een inklapregel onder de kaart Kabel (en in de kolom LeveranciersNummer van de tabel).
- **Stroom per ader bij de AWG** (wens gebruiker, later op 13-11): `KabelStroom` (Models/Kabel.cs): doorsnede uit de
  AWG-formule, stroom uit de tabel "chassis wiring" (AWG 10-32: 55/41/32/22/16/11/7/3,5/2,2/1,4/0,86/0,53 A; oneven =
  meetkundig gemiddelde van de buren), en bundelfactoren naar het aantal aders (4-6 80%, 7-9 70%, 10-20 50% …). Hint
  onder het veld AWG (`StroomHint`), met een wolkje dat zegt dat het een richtwaarde is en dat isolatie, temperatuur
  en de connector lager kunnen begrenzen. Alleen in het scherm, niet op de tekening.
- **Aders vastlijmen** (wens gebruiker, later op 13-11: "als globale instelling"; opgevat als één instelling per kabel,
  voor elke kant met een connector): `KabelSpec.AdersLijmen`, vinkje in de kaart Kabel. Tekening: gele markering met
  GLUE bij de aderingang van elke connector, en een extra genummerde eis (`KabelTekening.LijmTekst`, ook in de
  spec-tekst). Welke lijm staat er niet bij; dat kan in het vak Eisen.
- **Kabel of losse aders** (wens gebruiker, later op 13-11): `KabelSpec.Uitvoering` (`KabelUitvoering.Kabel` /
  `LosseAders`; ontbreekt in oudere JSON = Kabel). Keuzelijst bovenaan de kaart Draad; bij losse aders zijn afscherming,
  buitendiameter, mantelkleur en krimpkous weg uit het scherm (`KabelSpec.HeeftKous` = krimpkous aan én geen losse aders;
  de opgeslagen krimpkousvelden blijven staan, dus terugschakelen naar kabel geeft ze terug). Tekening: in plaats van de
  mantel loopt elke ader als eigen gekleurde lijn van P1 naar P2 (`KabelTekening.BundelY`), stuklijstregel Wire wordt
  "single wires, no jacket" met het aantal aders als Q'TY, geen Sleeve-regel, titel "n single wires", open eind
  "strip wires n mm". Het LDZY-nummer blijft W + de cijfers van het draadtype; of LDZY voor losse aders een andere
  categorieletter gebruikt is niet bekend. Getest lokaal: schakelen, tekening met connector en met open eind.
- **Connectortypes uit een eigen tabel** (wens gebruiker, later op 13-11): tabel `KabelConnectoren`
  (**`KabelConnectoren_MariaDB.sql`, zelf draaien**; zet de 59 types van de gebruiker erin: JST GH 1,25 mm 2-12P (GHR-xxV-S, contact SSHL-002T-P0.2), JST PH 2,0 mm 2-8P
  (PHR-x, contact SPH-002T-P0.5S), JST XH 2,5 mm 2-8P (XHP-x, contact SXH-001T-P0.6), Molex Mini-SPOX 2,5 mm 2-8P
  (serie 5264, housing 50-37-50x3, terminal 08-70-1039; later op 13-11 toegevoegd, het aantal is daarmee 66), Molex Pico-Lock
  1,5 mm 2-12P (504051-xx01, terminal 504052-0098), Pico-Lock 2,0 mm 2-6P (205341-02xx; **bestaat niet boven 6 pinnen**,
  terminal 205342-5128 of -5028), Pico-Clasp enkelrijig 1,0 mm 2-15P (501330-xx00, terminal 501334-0100) en dubbelrijig
  20/30/40/50P (501189-xx10; terminal uit de 501193-serie, uitvoering nog niet gekozen). Nummers nagezocht bij
  distributeurs via zoekresultaten (molex.com was niet bereikbaar); Pico-Clasp 6, 10, 11 en 13 pinnen zijn uit de reeks
  afgeleid en staan zo in de opmerking. Het script zet ook de naam Micro-Lock Plus recht in de al opgeslagen
  voorbeeldkabel): een regel per housing met
  Familie, Pinnen, Steek (tekst, zodat "1,5" en "1.5" allebei mogen; `KabelConnector.LeesSteek`), Housing, Terminal,
  Opmerking, Actief. Onderhouden als gewone beheertabel (`BeheerTabellen`, sleutel `kabel-connectoren`,
  `/beheer/tabel/kabel-connectoren`; link "Connectortypes beheren ↗" in de kaart P1 en een menu-item voor het zoekpalet).
  `IKabelRepository.ConnectorenAsync` geeft de actieve types (lege lijst als de tabel er niet is). In de configurator
  staat dan bij een connector de keuzelijst **Type uit onze lijst**: kiezen = `KabelConnector.ZetOp` (familie, steek,
  pinnen, housing, terminal); de velden blijven vrij aan te passen, en "— zelf invullen —" is wat er staat als de
  housing bij geen type hoort (`PastOp`). Een steek buiten het schema van LDZY toont in de keuzelijst Steek en in het
  nummer een `?`. De gebruiker levert de lijst van gebruikte types nog aan. Getest lokaal met voorbeeldtypes (kiezen
  vult in, nummer en tekening volgen); het beheerscherm zonder tabel meldt dat de tabel ontbreekt. **Niet getest**: met
  de echte tabel (lezen, en regels toevoegen via het beheerscherm).
- **Nog niet** (volgende stappen, nog niet besloten): een MDE-artikel of bestelregel uit een kabel maken, de PDF in de
  filestore, een lijst van draadtypen (nu vrije tekst), richtprijs/MOQ. Open vragen aan LDZY:
  welke families en draden ze standaard voeren, of ze onze spec als bestelbasis nemen, minimumaantallen.

## Sonos: volume (okt 2026)

Gebouwbeheer ▸ Sonos (`/gebouw/sonos`, pagina `SonosVolume.razor`: de naam `Sonos` botst met de geïnjecteerde
service). Alleen volume en dempen, op verzoek van de gebruiker. `Services/SonosService.cs` praat lokaal UPnP/SOAP
met poort 1400 (geen Sonos-account of cloud): `ZoneGroupTopology#GetZoneGroupState` voor de speakers (alleen
`ZoneGroupMember` zonder `Invisible="1"`; surround/sub zijn `Satellite`), `RenderingControl` voor Get/SetVolume en
Get/SetMute. Config `Sonos:Adressen` (een adres is genoeg; leeg = scherm toont uitleg). De pagina ververst elke
10 s, niet tijdens het schuiven. Zoeken via SSDP vanaf de ontwikkel-pc gaf geen antwoord; daarom vaste adressen.
Speakers (13-10-2026, 172.16.10.x): Kantoor Elektro .5, Edwin&Peter .7 (+ .1 onzichtbaar, stereopaar), WP
Mechanisch .6, Mancave .43 (+ .44), Fablab .215. Volume zetten getest door de gebruiker.

- **Bediening in `Components/SonosPaneel.razor`** (de pagina gebruikt het ook). Volume gaat al tijdens het schuiven
  naar de speaker (`@oninput`): per speaker loopt hoogstens één opdracht, daarna alleen de nieuwste stand.
- **Wat speelt er** (alleen lezen): per groep bij de hoofdspeaker (`Coordinator` uit de topologie) via AVTransport
  `GetTransportInfo`/`GetPositionInfo` (DIDL: title, creator, album, albumArtURI, streamContent); radio: zender uit
  `GetMediaInfo`, nummer uit `streamContent`; TV (`x-sonos-htastream`) en Line-in (`x-rincon-stream`) apart.
  Hoes via de server: `/sonos/hoes/{uuid}` (alleen bekende speakers, alleen image/*). Ververst elke 5 s.

## Compressor: systeemdruk (18-11-2026)

Wens gebruiker: de druk tonen op de compressorpagina (LREAL, in bar). Eerst opgegeven als
`pLights.Compressor_BufferTankLevel` (niet te lezen, zie onder), daarna de globale **`HMI_SystemPressure`**.
- `IPlc.LeesGetalAsync(tag)` (nieuw, tot nu toe las de koppeling alleen BOOL): `OmronPlc` met
  `Tag<LrealPlcMapper, double>` (eigen cache `_getallen`), `DemoPlc` geeft een getal rond 7 dat op en neer gaat.
  `Components/CompressorPaneel.razor` (desktop en `/mobiel/compressor`) leest hem elke 5 s samen met de status en toont
  "6,3 bar · systeemdruk"; mislukt het lezen, dan "– bar · geen meting" met de reden in het wolkje (geen melding
  bovenaan: die zou elke 5 s terugkomen).
- **De opgegeven naam is niet te lezen** (proef vanaf de ontwikkel-pc tegen 172.16.3.3, alleen lezen; de status
  `HMI_CompressorStatus` kwam wel door): `pLights.Compressor_BufferTankLevel` geeft bij libplctag `ErrorBadParam` (een
  naam met een punt kan bij PlcType Omron niet), en `pLights` en `Compressor_BufferTankLevel` los geven
  `ErrorNotFound`. `pLights` is dus een programma (of een niet-gepubliceerde structuur): alleen een **globale variabele
  met Network Publish "Publish Only"** is over EtherNet/IP op te vragen, zoals de `HMI_`-variabelen.
  `Gebouw.CompressorDrukTag` = `HMI_SystemPressure` (keuze gebruiker); een andere naam kan met `Plc:CompressorDrukTag`
  in appsettings.json. `OmronPlc.Uitleg` zegt het bovenstaande bij een naam met een punt.
- **Gelezen uit de echte PLC** (scratchpad-console `druktoets`, alleen lezen): `HMI_SystemPressure` is 8 bytes en gaf
  met `LrealPlcMapper` 6,30 / 6,30 / 6,29 bar. De pagina zelf is alleen in de demostand bekeken.

## Gebouwbeheer als zwevend venster (okt 2026)

Op verzoek: Gebouwbeheer is iets voor even tussendoor, dus het menu opent het als zwevend venster rechts boven
het huidige scherm (`MenuModule.Venster`, `MainLayout`: `_venster`, Esc of ✕ sluit, ↗ opent de losse pagina).
Geldt voor Verlichting, Zonwering, Compressor, Sonos, Alarm en Camera's (die laatste is de pagina zelf, breder
venster). De pagina's onder `/gebouw/...` blijven bestaan (links, zoekpalet). Energie heeft nog geen scherm.

## Activity board (15-10-2026, fase 1)

Naar "Design specificatie MDE Activity Board" (Claude Doc van Freek Moerland, gedeeld artifact) en prototype
`MDE_Activity_Board.html` v0.5 (in de code v0.4; lag in Downloads van de gebruiker). Besluiten gebruiker: in de app
(de spec liet het nog los), database in plaats van browseropslag, stijl van de app (MDE-rood als accent, chip- en
statuskleuren uit het prototype), eigen menu-item (`/activityboard`, project kiezen op het startscherm), in fasen.
- **SQL:** `ActivityBoard_MariaDB.sql` (gebruiker voert uit): `ActivityBoards` (Project -> Board een-op-veel,
  release 1 één per project via `ZorgVoorBoardAsync`), `ActivityBoardProblemen` (Positie = prioriteit),
  `ActivityBoardTypes`, `ActivityBoardActiviteiten` (status als code: backlog/next/bezig/testen/beoordeling/
  opgelost/nietopgelost; prioriteit 1-3; zes tekstkolommen) en koppeltabellen voor problemen, types en personen
  (Werknemers). Namen uniek per board via unieke index (general_ci: hoofdletters tellen niet). Verwijzingen op id.
- **Code:** `Models/ActivityBoard.cs` (statussen, prioriteit, palet, initialen/avatarkleur zoals het prototype),
  `Services/IActivityBoardRepository.cs` (elke wijziging direct, per veld of koppeling; slepen in één transactie),
  `Services/ActivityBoardLive.cs` (singleton-event: andere schermen op hetzelfde board laden opnieuw; niet tijdens
  slepen), `Components/Pages/ActivityBoard.razor`, `wwwroot/activityboard.js` (slepen van kaarten en problemen met
  muis en touch, 300 ms vasthouden; pijltjes op de greep), CSS met prefix `ab-` in app.css.
- **Kernregel:** een kaart staat in de baan van het gekoppelde probleem met de laagste Positie (`Lane`). Slepen
  volgt spec §4 (andere baan vervangt het probleem van de bronbaan; "Geen probleem" wist alle koppelingen;
  ingeklapte baankop = alleen het probleem), daarna wordt het doelvak 0..n genummerd.
- **Nieuw via "+ Activiteit"** komt pas in de database als er een titel is (`_open.Id == 0` tot dan). Verwijderen
  van een activiteit gaat zonder vraag, met "Ongedaan maken" (zet een kopie terug, nieuw id).
- **Lokaal testen zonder database:** `ActivityBoard__Geheugen=true` (GeheugenActivityBoardRepository). Getest
  15-10-2026 in de browser: problemen/types toevoegen, hernoemen, dubbele naam, verwijderen met bevestiging,
  prioriteit met pijltjes, snel aanmaken, detailpaneel, slepen (kolom, baan, volgorde, ingeklapte kop),
  tabellen, filters, zoeken, verwijderen + ongedaan, live in een tweede tabblad.
- **Soorten board** (15-10-2026, op verzoek): een board hoort bij een project, een klant (relatie, `RelatieID`;
  één per klant) of niets (vrij board met alleen een naam). Script `ActivityBoard_Soorten_MariaDB.sql` (ProjectID
  NULL, kolom RelatieID); zonder dat script werkt alles als voorheen en verbergt het scherm klant/vrij/Koppelen
  (`SoortenAanwezigAsync`). Startscherm: filter op soort, "Board openen of maken" met Project / Klant (zoekt via
  `IRelatieRepository.ZoekAsync`, alleen klanten) / Vrij board. Kop: naam als invoerveld (leeg = naam van project
  of klant; een vrij board moet een naam hebben) en **Koppelen…** (zelfde zoekvak): `KoppelBoardAsync` weigert een
  project of klant die al een board heeft; Losmaken bewaart eerst de huidige titel als naam. De gegevens hangen aan
  het board, dus koppelen verplaatst alles mee. `In dienst` in Werknemers is een datum; in dienst = `Uit dienst` = 0.
- **Fase 2 (nog niet):** snel-editor met Wie/Type/Probleem/Prio en toetsenbord (Tab/komma/Backspace), kaartmenu
  (drie bolletjes), ongedaan maken van alle eigen wijzigingen (40 stappen), Tab binnen het detailpaneel houden,
  FLIP-animatie. Open vragen spec §6: wie toewijsbaar is (nu iedereen in dienst; uit dienst blijft zichtbaar).

## Snelbalk bovenin (15-10-2026)

Op verzoek: per gebruiker maximaal 10 tegels (icoon of eigen plaatje + naam) in de bovenbalk van elke pagina
(`Components/Layout/Snelbalk.razor`, in MainLayout links van de gebruikersnaam). ☆ zet het huidige scherm erbij (naam
= paginatitel zonder " — MDE", anders de naam uit het menu via `SnelIconen.MenuNaam`) en opent het bewerkvenster; ★ haalt
het eraf. Rechts klikken of ✎ (bewerkmodus) = naam, adres (binnen de app of http(s)), icoon of eigen plaatje, ◀ ▶,
verwijderen; slepen = volgorde; Alt+1 … Alt+0 (`wwwroot/snelbalk.js`, op `e.code`).
- **Opslag:** `Snelkoppelingen_MariaDB.sql` (gebruiker voert uit), `ISnelkoppelingRepository` (MySql / Geen / Geheugen via
  `Snelbalk__Geheugen=true`). Gebruiker = `w:<Werknemer-id>`, zonder koppeling `e:<e-mail>`. Zonder tabel geen balk.
- **Iconen:** Lucide v0.460.0 (ISC) in `wwwroot/iconen` (sprite + tags + licentie), gecontroleerd: alleen vormen.
  `SnelIconen` leest de sprite één keer; zoeken op naam, Engelse trefwoorden en een lijst Nederlandse woorden.
  Geen icoon gekozen = automatisch het icoon van de module (Menu.cs, `AutoIcoon`).
- **Eigen plaatje:** de browser verkleint naar 64x64 PNG (canvas, vierkant uit het midden); de server accepteert alleen
  een PNG-data-URL tot 100 kB en bewaart de bytes in `Plaatje`.
- **Zwevende vensters** (Gebouwbeheer, MenuModule.Venster): een tegel met zo'n adres opent het venster (EventCallback
  OpenVenster naar MainLayout) in plaats van de pagina; de ster staat in de kop van het venster (MainLayout roept
  Snelbalk.WisselAsync aan; Gewijzigd laat MainLayout opnieuw tekenen). .snel-modal z-index 1000 (boven het venster).
- **Zijbalk:** de blokjes "Snel" (Ureningave, Mail, Agenda) en "Recent" zijn weg (verzoek gebruiker); Ureningave, Mail en
  Agenda staan in het zoekvenster (Ctrl+K). RecentPagesService houdt nog bij, maar wordt niet meer getoond.
- **Nog niet:** standaardset van Beheer, tellingen op tegels.

## Werkplekken: gedeelde pc's zonder Google-account (15-10-2026)

Pc's waar meerdere mensen aan werken (robots, magazijn/inboeken). Besluit gebruiker: **geen Google-account per werkplek**
(licentiekosten) en de keuzes **in de app**, niet in de agent (de agent-instelling `gedeelde_werkplek` uit 1.17 is in
1.18.0 weer weg; de agent doet alleen hardware). Mailen vanaf een werkplek = **een alias per werkplek**.
- **Tabellen** `Werkplekken_MariaDB.sql` (gebruiker voert uit): `Werkplekken` (naam, WerknemerID = een niet-persoon in
  Werknemers voor rechten en historie, Productie, Startpagina, MailAfzender = alias, MailAccount = het account waar de
  alias als "verzenden als" op staat, Actief, KoppelCode + KoppelCodeTot) en `WerkplekApparaten` (gekoppelde pc's).
- **Koppelen**: Beheer ▸ Werkplekken (recht Beheer of Directie) maakt een code van 6 tekens (30 min, eenmalig); op de pc
  `/werkplek/koppelen` (minimal API + `Pagina()`, geen Google nodig, `DisableAntiforgery`) → cookie met claims
  `mde:werkplek`/`mde:apparaat`, 365 dagen glijdend (`WerkplekLogin`). `OnValidatePrincipal` = `WerkplekLogin.ControleerAsync`:
  per minuut per apparaat naar de database; ontkoppeld of werkplek uit = uitgelogd bij het volgende laden (een lopend
  Blazor-circuit merkt het pas bij herladen). `Vergeet` na koppelen/ontkoppelen.
- **In de app** (`HuidigeGebruiker.Werkplek`): label "👥 <werkplek>" in plaats van naam + Uitloggen; Agenda uit (pagina
  en zoekvenster); Mail = alleen een verstuurformulier vanaf de alias (`MailPostbussen.Werkplek`, `MailPostbus.Afzender`:
  serviceaccount werkt namens MailAccount, From = alias; `Voor(ik)` geeft op een werkplek niets, dus ook geen mail lezen bij
  Relaties); Productie alleen met agent én Productie aan (menu + tab Programmeren); startpagina bij openen op "/";
  snelbalk per werkplek (`p:<id>`). **Financiën en Werknemers nooit op een werkplek** (besluit gebruiker, ook niet met
  rechten): `Mag()` geeft daar false voor Financial, MagFacturenGoedkeuren, HRM en **Directie** (Directie opent overal ook
  financiën); modules verborgen (`HuidigeGebruiker.ModulesNietOpWerkplek`), zoekvenster zonder die schermen en zonder
  werknemersnamen, en `MainLayout` toont op `<module>/*` en `module/<module>` een melding in plaats van de pagina
  (`HuidigeGebruiker.DichtOpWerkplek`). Rabobank-koppeling gaat op e-mail, dus al dicht. Andere verstuurplekken (factuur, NDA) gebruiken nog `MailService.Eigen(Ik.Email)`.
- **Wie werkt er** (`Components/Layout/WerkplekMedewerker.razor`, besluit gebruiker: naam + pincode, 30 min): "🙋 Wie ben
  jij?" → naam (personen in dienst) → pincode van 4 cijfers via cijferblok of toetsenbord. Aangemeld = op dat apparaat
  `WerkplekApparaten.MedewerkerID`; `HuidigeGebruiker.WerknemerId` wordt dan die persoon (historie, "Mijn activiteiten"),
  `Mag()` blijft de rechten van de werkplek. `wwwroot/werkplek.js` meldt elke minuut of er geklikt/getypt is
  (`TikAsync`: LaatsteActiviteit bijwerken en ander tabblad volgen); na `Pincode.Duur` = 30 min zonder activiteit is er
  weer niemand. Pincode: tabel `WerknemerPincodes`, PBKDF2-SHA256 met zout (`Pincode`), 5 fout = 5 min wachten (in het
  geheugen van de server). Instellen: Werknemers ▸ Mijn pincode (`/mijn-pincode`, niet op een werkplek; 0000/1234 e.d.
  geweigerd); wissen: Beheer ▸ Werkplekken. Geheugenversie: Kees Blok (5) heeft testpincode 2580.
- **Werkplek gebruiker** (vinkje bij Werknemers ▸ Status, kolom `Werknemers.Werkplekgebruiker` uit het script): alleen
  die personen staan bij "Wie ben jij?" en alleen zij kunnen zich aanmelden (`MeldAanAsync` controleert het ook). Zonder
  de kolom: alle personen in dienst (`PersonenAsync` kijkt een keer of de kolom er is).
- **Op slot** (besluit gebruiker): zolang niemand aangemeld is (ook na Ik stop en na 30 min) ligt er een dicht scherm
  over de app met dezelfde naam/pincodekeuze, zonder Annuleren. Tweede `<WerkplekMedewerker Slot="true" />` los van de
  bovenbalk, omdat die in volledig-schermmodus verborgen is; de app eronder blijft staan, dus na aanmelden ga je verder
  waar je was. Verlopen van de 30 min geeft geen eigen gebeurtenis: `TikAsync` meldt `MedewerkerGewijzigd` als het
  resultaat anders is dan de vorige keer. Geen slot zolang geen enkele werkplekgebruiker een pincode heeft.
  **Valkuil (gevonden bij de eerste test op de server):** `HuidigeGebruiker.ZorgGeladenAsync` zette eerst `_geladen` en
  laadde daarna; een tweede onderdeel dat tegelijk startte kreeg dan een lege gebruiker (geen werkplek → geen slot).
  Nu wacht iedereen op dezelfde `Task`. Lokaal met de geheugenversie zie je zoiets niet (die antwoordt meteen).
- Lokaal testen: `Werkplekken__Geheugen=true`. Getest: aanmaken, code, koppelen (ook met kleine letters/streepje),
  foute code, startpagina, label, geen uitlog/Beheer/Productie, Agenda dicht, mailformulier (met een nep-serviceaccount,
  **niets verstuurd**), uitgelogd na verdwijnen van het apparaat; wie-werkt-er: foute/goede pincode, geen pincode, 5x fout = geblokkeerd, Ik stop,
  blijft na herladen. Niet getest: echt versturen via een alias, en het verlopen na 30 minuten (niet afgewacht).

## Historie van een exemplaar opschonen (15-10-2026)

Op verzoek (testen van de software gaf veel niet-relevante rode regels): met het recht **Directie** staat op
Producten ▸ exemplaar ▸ Historie een vinkjeskolom; het vinkje in de kop kiest alle getoonde regels (dus samen met
het filter "alleen mislukt"). Knop "🗑 n regel(s) wissen…" vraagt bevestiging (geen terugval op 'ja' als de vraag
niet getoond kan worden) en wist **definitief** (`IProductRepository.VerwijderHistorieAsync`, DELETE op
`ProductHistorie`; er is geen isDeleted-kolom). Alleen aangevinkte regels die nu zichtbaar zijn tellen mee.
Met "incl. onderdelen" kunnen ook regels van een onderdeel gewist worden; de vraag noemt dat. Er komt geen
regel "gewist" in de historie zelf (dat zou het opschonen tenietdoen).

## Open punten (okt 2026)
- Ingenia: HW-overstroom na firmware 2.11 (geïsoleerde test op de rig), 33→32-bit BiSS-frame.
- Mosrac USB-kastje (VID 6B6B): eigen protocol onbekend; `taken/encoder_usb.py` is niet in gebruik.
- Idee: snelheidslus-staprespons en J-schatting als tuninghulp (nog niet bouwen zonder akkoord).

## Rabobank-koppeling (bankafschriften elk uur)

- Business Account Insight (Direct Connector), geen PSD2. `Services/RabobankKoppeling.cs`: OAuth2
  (scope `bai.accountinformation.read`), mTLS-clientcertificaat en ondertekende verzoeken (Date,
  Digest sha-512, X-Request-ID, Signature rsa-sha512 met keyId = serienummer decimaal,
  Signature-Certificate). Tokens versleuteld in `C:\ProgramData\MDE\rabobank-<omgeving>.dat`;
  refresh-token is eenmalig, dus elk nieuw token wordt meteen bewaard.
- `Services/RabobankOphaler.cs` (BackgroundService, singleton): elk `IntervalMinuten` de laatste
  `DagenTerug` dagen. **Sandbox schrijft nooit** en raakt de echte tabel niet; Productie pas met
  `Wegschrijven: true` (daarvoor "alleen kijken": telt wat nieuw zou zijn).
- Ontdubbelen (`IBankRepository.VoegApiRegelsToeAsync`): volgnummer op rekening, óf rekening + datum +
  bedrag + saldo — vangt CSV-regels als `entryReference` anders nummert dan Volgnr.
- Koppelen: `/rabobank/koppel` en redirect-URI `/rabobank/terug` (Financial/Directie). Status en
  "Nu ophalen" bovenaan Banktransacties. In de sandbox staat de eerste pagina ruwe JSON in
  `C:\ProgramData\MDE\rabobank-sandbox-voorbeeld.json` om de veldnamen na te lopen.
- **Sandbox werkt (13-10-2026)**: koppelen, rekeningen, saldi en transacties. `dateFrom`/`dateTo` moeten
  een UTC-tijdstip zijn (`2026-02-22T06:00:00.000001Z`), een kale datum geeft 400. Na het terugkomen van
  de Rabobank toonde Banktransacties eenmalig "geen rechten" (F5 hielp).
- **Nog niet nagelopen**: veldnamen van transacties (o.a. `balanceAfterBooking`,
  `raboTransactionTypeName`, of bedragen met teken komen), paginering (`_links.next`), en het
  token-endpoint met mTLS.

## Opbouwboom per producttype (12-11-2026, voorstel Sjoerd Quist deel 1 en 2, daarna als boom)

Voorstel en keuzes: artifact "MPR-robot opbouwfases" (claude.ai/artifact/QX2tdEnmJcax53mVsGt1Hs, collectie `keuzes`).
Keuzes 11-11-2026: fases instelbaar per producttype; aparte blokkade per fase (fase op "failed", handmatig op te lossen
met vastgelegde actie en foto's); status TEST vervalt; opmerking krijgt automatisch de actieve fase (aan te passen);
iedereen mag overslaan; duurtest: serienummer in de download van de SD-kaart; veld Opmerkingen op Algemeen blijft;
samenstelling/attributen corrigeren met een recht; volgorde van bouwen akkoord.
Wens gebruiker 12-11-2026: fases, subfases en stappen in **één boom**, daar te onderhouden; het slot (op volgorde) **per
item instelbaar**; een hoofdfase afronden met de **knop Fase klaar**.

- **Eén tabel**: `ProductOpbouwStappen` met `ParentStapID` en `OpVolgorde` (`ProductOpbouwBoom_MariaDB.sql`); status per
  exemplaar in `ProductOpbouwStatus` (+ `Overgeslagen`); `ProductHistorie.FaseStapID` = de hoofdfase van een regel.
  `ProductFases_MariaDB.sql` (eerste versie, losse fasetabellen) is in productie gedraaid; het boomscript zet die om
  (fases worden items, stappen eronder, stand en historie over). `ProductFases`, `ProductFaseStatus` en de kolommen
  `FaseID` zijn daarna **NIET MEER IN GEBRUIK**. Zonder boomscript: losse stappen zonder fases (`HeeftBoomAsync`).
- **Regels** in `Models/Opbouw.cs` (`OpbouwBoom`): item met kinderen = (sub)fase, zonder = stap. Hangt er op het bovenste
  niveau iets onder een item, dan is het een type met fases en zijn álle items van dat niveau hoofdfases (op volgorde;
  actief = de eerste die niet `Klaar` is). Hoofdfase af = afgerond met de knop of overgeslagen; subfase af = alles
  eronder af; stap af = afgevinkt of niet verplicht (`Moet`; een oude eindcheck, Soort 'controle', telt als verplicht).
  `Vrij(item)` = in de actieve hoofdfase, en bij een ouder met `OpVolgorde` pas als alles erboven af is.
- `Components/OpbouwLijst.razor`: de boom bij een exemplaar (hoofdfases ingeklapt/actief/op slot, `Tak` recursief,
  `Vink` controleert `Vrij` ook server-side, Fase klaar / Overslaan). Gebruikt in Producten (tab Opbouw; het tabblad
  Eindcheck is weg, ook bij het type), ProductieProduct en ExemplaarWerk.
- Onderhoud bij het type: `Components/OpbouwBoomBewerker.razor` (wens gebruiker later op 12-11-2026: "erg druk
  formulier met veel knopjes", bedienen zoals de calculatieboom). Per rij alleen greep ⠿, in-/uitklappijl, naam en
  omschrijving (velden zonder rand tot je erin staat) en kleine labels voor wat afwijkt ("↓ op volgorde", "optioneel",
  📎 n; klik = uitzetten/openen). **Slepen** met de greep: bovenste kwart van een rij = ervoor, onderste = erna (de
  streep staat onder het hele item met wat eronder hangt, daar komt hij ook), midden = eronder hangen (achteraan);
  niet op zichzelf of iets wat eronder hangt. **Sneltoetsen**: Ctrl+Enter nieuw item hierna, Ctrl+Shift+Enter nieuw
  item eronder, Alt+Shift+←/→ uit-/inspringen, Alt+↑/↓ schuiven, ↑/↓ zelfde veld in de rij erboven/eronder, Esc sluit
  het menu. **Rechtermuismenu** (of ⋯ op de rij): dezelfde handelingen plus Verplicht (stap) / Op volgorde ((sub)fase),
  Documenten en Verwijderen… (met alles eronder; `VerwijderStapAsync` haalt de hele tak weg). Balk: + Nieuw item,
  Uitspringen, Inspringen, status ("Opgeslagen · tijd") en de sneltoetsen.
  Het browserdeel is `window.mdeBoomBewerk` in App.razor (`koppel(el, net)`, `focus(el, id)`; **niet** `mdeBoom`, dat
  is het verhangen van werkorders bij Projecten): tekent de aanwijzers (`sleep-voor/na/in`, `sleept`) en roept
  `Verplaats(bron, doel, zone)`, `OpenMenu(id, x, y)`, `SluitMenu()` en `Toets(id, actie)` aan. Een sneltoets stuurt
  eerst een `change` van het veld waar je in staat, zodat wat je net typte bewaard is. Alle wijzigingen lopen door één
  `SemaphoreSlim` (volgorde van geven). Na een wijziging in de opbouw roept de bewerker `OpGewijzigd` aan; Producten
  laadt dan met `HerlaadOpbouw` (zonder eerst leeg te maken, anders verdwijnen de rijen even en is de cursor weg) en
  de bewerker zet de cursor terug (`_focusNa`). Zonder boomkolommen (`BoomAan` false): platte lijst, alleen ervoor/erna.
  Lokaal getest met een tijdelijke repository in het geheugen (scratchpad `boomb_tijdelijk.py`): alle sneltoetsen,
  menu, slepen (ervoor, erna, eronder, weigeren onder zichzelf), inklappen, verwijderen, licht en donker. **Niet
  getest**: tegen de echte tabel, de platte lijst zonder boomkolommen, documenten uploaden, en slepen met een echte muis
  (de test stuurde de sleepgebeurtenissen vanuit de pagina).
- Historie: `VoegHistorieToeAsync(..., faseId)`; niet opgegeven = subquery op de actieve hoofdfase, dus alle bestaande
  aanroepen krijgen vanzelf een fase. Kolom Fase (klik = aanpassen, `ZetHistorieFaseAsync`) en filter op fase.
- Getest lokaal met tijdelijke nep-gegevens (scratchpad `boom_tijdelijk.py`), niets geschreven. **Niet getest**: het
  boomscript zelf, alles wat schrijft (afvinken, Fase klaar, Overslaan, in-/uitspringen, verwijderen), de fase in
  nieuwe historieregels.
- Het voorstel is hiermee af: deel 3, 4 en 5 en "Programmeren en testen in de fases" staan hieronder.
- **Nummers in de bewerker** (wens gebruiker 14-11-2026: "ik zie de 1, 2, 3 alleen als er een kind aan een ouder hangt"):
  `OpbouwBoomBewerker` zet nu bij elk item op het bovenste niveau een nummer (`Wortels.IndexOf + 1`). Een hoofdfase houdt
  het gevulde bolletje; een gewone stap in een type zonder fases krijgt een licht omlijnd bolletje (`boomb-nr-stap`), met
  in het wolkje dat de items hoofdfases worden zodra er iets onder een item hangt. Alleen de bewerker; het afvinken bij
  een exemplaar en `FaseNummer` (alleen voor hoofdfases) zijn ongewijzigd. Lokaal bekeken op type 34 (zonder fases) en 31.

## Programmeren en testen in de fases (12-11-2026)

Laatste stuk van het voorstel van Sjoerd Quist. Script: `ProductOpbouwStapFases_MariaDB.sql` (tabel `ProductStapFases`:
producttype, blok, hoofdfase). **Zonder gekozen fase verandert er niets**; zonder script ook niet
(`IOpbouwRepository.HeeftStapFasesAsync`).

- **Bij het type**: Producten ▸ type ▸ tab Techniek ▸ Stappen: achter elk blok (`ProductStap.MetFase`: Uitlezen,
  Programmeren, Testen, NodeAdres, Duurtest; niet Opbouw) een keuze uit de hoofdfases (`ZetStapFaseAsync`). Alleen
  Directie (`MagTechniek`), zoals de rest van dat blok.
- **De regel** staat in `StapFaseStand` (Models/Opbouw.cs; `LaadAsync(repo, type, exemplaar)`): een blok met een fase
  is alleen te gebruiken als die fase de **actieve** hoofdfase is (`OpSlot`). Een fase die niet meer bestaat telt niet.
- **`ExemplaarWerk`** past de regel zelf toe (dus ook op de werkplek, Test PCB): `ToonUitlezen/Programmeren/Testen/
  NodeAdres/Duurtest` = `HeeftBlok(stap) && Blok(stap)`. Blokken van een andere fase verdwijnen en bovenaan staat een
  balk "🔒 Niet in deze fase: … (fase n · naam)" met **✎ Buiten de fase om…** (recht Productcorrectie of Directie,
  bevestigen, één historieregel "Programmeren en testen buiten de fase om geopend: …"; geldt tot het scherm sluit).
  Parameter `AlleenFase`: alleen de blokken van die fase (geen balk). `NaOpbouw` herlaadt de stand als de afvinklijst
  in hetzelfde scherm staat (werkplek).
- **In de fase**: `OpbouwLijst` heeft `FaseActies` (`RenderFragment<OpbouwStap>`); Producten vult die met
  `<ExemplaarWerk AlleenFase="fase.Id" …>`. In de actieve fase staat een inklapbaar blok (`details.opb-acties`,
  standaard dicht) "⚙ Programmeren en testen in deze fase: …"; in de andere fases, en waar geen `FaseActies` is
  meegegeven (werkplek), alleen een regel met de namen. De blokken werken **ook bij een open fout** (om de oorzaak te
  vinden): alleen afvinken, invullen en afronden staan dan op slot. Blokken afronden is geen voorwaarde voor Fase klaar
  (daar zijn de afvinkstappen voor).
- **Productie ▸ Producten** (`ProductieProduct`): de eigen stap Duurtest toont 🔒 met de fase als die niet actief is.
- Het tabblad Programmeren en testen blijft bestaan (blokken zonder fase, blokken van de actieve fase, en buiten de
  fase om). "Eerst uitlezen" geldt per scherm: staat Uitlezen in een andere fase dan Node-adressen, dan vraagt het
  scherm van die latere fase er niet om (de serienummercontrole van deel 4 draait daar wel).
- Getest lokaal in het geheugen met de nagebootste agent (scratchpad `d3_tijdelijk.py`, `nepagent.py`): fase kiezen
  bij Techniek, blokken in de actieve fase (inklapbaar, blijft open na een vinkje), namen in de andere fases, slot en
  "buiten de fase om" op het tabblad. **Niet getest**: de echte tabel en het script, de werkplekschermen (Test PCB,
  Productie ▸ Producten), de duurtest in een fase (lokaal geen filestore) en het recht zonder de tijdelijke "alles mag".

## Opbouw deel 5: invullen in de fase, tabblad Info, corrigeren met een recht (12-11-2026)

Voorstel Sjoerd Quist deel 5 ("Documenten, Samenstelling en Attributen samen, alleen lezen; invullen gebeurt in de
fase"). Besluiten gebruiker 12-11-2026: het invullen in de fase **samen** met het tabblad bouwen (anders kan niemand
zonder recht nog iets invullen), en een **nieuw recht Productcorrectie**. Script: `ProductOpbouwDeel5_MariaDB.sql`
(`ProductNameAttributes.FaseStapID`, `ProductSamenstelling.FaseStapID`, `Werknemers.Productcorrectie`). Het tabblad
Info komt er altijd; het slot en de kolom Fase pas na het script (`IProductRepository.HeeftInvulFaseAsync`) en alleen
bij een type met fases. **Zonder gekozen fase verandert er niets**: het slot geldt per attribuut/stuklijstregel.

- **Bij het type** (Producten ▸ type): tab Attributen kolom "Invullen in fase", tab Samenstelling kolom "Inbouwen in
  fase" (keuze uit de hoofdfases; `ProductAttribuut.FaseStapId`, `StuklijstRegel.FaseStapId`). Een exemplaar-attribuut
  leest de fase via zijn standaardattribuut (`ProductNameAttributeID`), dus de keuze geldt meteen voor alle exemplaren.
- **In de fase** (`OpbouwLijst`, blok "Invullen in deze fase", fragment `Invullen`): de attributen van die fase als
  invoerveld en de stuklijstregels via `SamenstellingKiezer` met `AlleenFase`. Alleen in de **actieve** fase en niet
  bij een open fout; in andere fases staat hetzelfde blok als "Ingevuld in deze fase", alleen lezen. `OntbreektIn(f)`
  (lege verplichte attributen + nog niet gekoppelde halffabricaten) houdt **Fase klaar** tegen (ook server-side);
  Overslaan mag. Een attribuut invullen in de fase geeft een historieregel (soort Attributen, met de fase). Achteraf
  iets veranderen: Terug naar de fase (iedereen) of Corrigeren (recht).
- **Tabblad Info** (Producten ▸ exemplaar): Samenstelling, Attributen en Documenten onder elkaar; de tabs Documenten,
  Samenstelling en Attributen bestaan bij een exemplaar niet meer (bij het type wel). `ZorgTab()` en `ZetTabUitUrl`
  zetten een onthouden tab of een oude link (`?tab=Samenstelling`) om naar Info. Balk bovenaan (`info-slot`,
  `InfoMetSlot`): wat bij een fase hoort is alleen te lezen (🔒 met de fase); **✎ Corrigeren…** (`_corrigeren`, per
  geopend exemplaar opnieuw; `MagCorrigeren` = recht Productcorrectie of Directie) maakt alles bewerkbaar en zet
  "Correctie: …" in de historie (attribuutwaarde oud → nieuw, attribuut verwijderd, samenstelling, document
  verwijderd). **Documenten**: toevoegen mag altijd; verwijderen bij een type met fases alleen bij corrigeren
  (`DocumentOpSlot`). Op een werkplek gelden de rechten van de werkplek, niet van de aangemelde medewerker.
- **`SamenstellingKiezer`**: parameters `AlleenFase`, `AlleenLezen`, `Corrigeren`; zoekt de hoofdfases van het type
  zelf op (alleen als een regel een fase heeft), zodat het slot overal geldt, ook in stap 4 van Productie ▸ Producten
  (daar staat 🔒 en koppel je in de fase eronder). `OpSlot(regel)` wordt ook in `Koppel`/`Ontkoppel` getoetst (vrij
  zoeken kan een halffabricaat van een regel op slot vinden). Halffabricaten buiten de stuklijst ("Overig") en regels
  zonder fase blijven vrij.
- Niet op slot: wat Programmeren en testen zelf in attributen zet (uitgelezen serienummers, `BewaarDrives`), en de
  vraag bij het aanmaken van een exemplaar. De oude `Koppel`/`Ontkoppel` in Producten.razor worden niet meer gebruikt.
- Getest lokaal met alles in het geheugen (scratchpad `d5_tijdelijk.py` naast `d3_tijdelijk.py`: de fase per
  attribuut/regel en de waarden in het geheugen, schrijven naar de console): fase kiezen bij het type, Info met slot,
  oude link naar Info, Corrigeren (historie "Correctie:"), invullen in de actieve fase, Fase klaar tegengehouden tot
  alles is ingevuld, alleen lezen in andere fases. **Niet getest**: de echte kolommen en het script, het recht zonder
  de tijdelijke "alles mag" (de uitgeschakelde knop Corrigeren), echt koppelen/ontkoppelen in een fase (de test
  schreef niet), Productie ▸ Producten met een regel op slot, en het donkere thema van de nieuwe blokken.

## Opbouw deel 4: serienummercontrole bij node-adressen en duurtest (12-11-2026)

Voorstel Sjoerd Quist deel 4: niet per ongeluk node-adressen schrijven in, of een duurtest ophalen van, een andere robot
dan die gekozen is. Geen script en **geen nieuwe agentversie** nodig (de controle gebruikt het bestaande `/drives`).

- **Node-adressen** (`ExemplaarWerk`, venster Node-adressen): `ControleerBus()` leest de serienummers op de bus
  (`Agent("/drives")`, posities + 1: het uitlezen telt vanaf 0, de node-adressen vanaf 1) en zoekt elk nummer op met
  `ZoekOpDriveSerienummerAsync`. Goed = het halffabricaat is dit exemplaar zelf of zit erin (`Afstammelingen`); **vreemd**
  = het hoort bij een ander exemplaar (met `WaarZit` erbij in welke robot het nu zit, via `GetGebruiktInAsync`). Los
  exemplaar met een eigen MDE-slave zonder attribuut: het nummer in de EEPROM moet het serienummer van het exemplaar
  zijn. Geen serienummer (eRob) of een onbekend nummer telt niet mee.
  Uitkomst (`BusControle`): **Vreemd** → er wordt niets geschreven (melding, rode balk in het venster, historieregel
  "niet geschreven: op de bus zit … uit …", uitkomst mislukt); **Ok** (minstens één herkend, niets vreemd) → de vraag
  noemt "✓ Serienummers gecontroleerd"; **niet te controleren** (niets herkend, of lezen mislukt) → schrijven mag, met
  "LET OP" in de vraag. De controle draait na Lezen (kolom **Hoort bij** per slave) en **opnieuw vlak voor het schrijven**
  (de kabel kan intussen op een andere robot zitten). De historieregel van het schrijven eindigt op "(serienummers
  gecontroleerd)" of "(serienummers niet te controleren)". Zit een print er echt in maar staat hij niet in de
  samenstelling: eerst koppelen op het tabblad Samenstelling.
  Meteen hersteld: `NoemAliasSlaves` vergeleek de positie van het uitlezen (vanaf 0) met die van de node-adressen
  (vanaf 1) en nam dus het type van de buurman.
- **Duurtest** (`DuurtestService`): keuze 11-11-2026 "de PLC zet het serienummer in de download van de SD-kaart";
  later komt de bediening van de test erbij en kan het nummer vooraf gelezen worden. **Het formaat is nog niet
  afgesproken.** De app zoekt in de tekstbestanden van de log (`ZoekSerienummer`, niet-binaire bestanden tot 4 MB) een
  regel die begint met Serienummer, Serienr of Serial number, dan een scheidingsteken en een waarde met een cijfer
  (`StandaardPatroon`; een kopregel "Serienummer;Datum" en een los "SN" tellen bewust niet, een log kan ook
  drive-serienummers noemen). `ZelfdeSerienummer`: 032 = 32, "MPR1-0032" = 32. Ander serienummer → uitzondering, er wordt
  **niets opgeslagen** (de aanroeper zet "Duurtest: log ophalen MISLUKT — …" in de historie). Geen serienummer in de log →
  doorgaan zoals voorheen met "geen serienummer in de log, niet gecontroleerd" in de historie, tenzij
  `Productie:Duurtest:SerienummerVerplicht` aan staat. `Productie:Duurtest:SerienummerPatroon`: eigen regex (eerste
  groep = het nummer); lege tekst = niet controleren.
- Getest: node-adressen in de browser met een nagebootste agent (scratchpad `nepagent.py`, poort 5066, echte
  serienummers van MPR-1 16 en MPR-1 4): goed, vreemd (niets geschreven), niet te controleren, en schrijven na de
  controle; historie en schrijven naar de console. Duurtest: `ZoekSerienummer`/`ZelfdeSerienummer` met voorbeeldlogs
  (scratchpad `d4toets`). **Niet getest**: echte hardware en de echte agent, een los exemplaar (print direct
  aangesloten, MDE-slave), of `/drives` op een echte robot evenveel slaves geeft als `ecat.alias` (anders staat er een
  waarschuwing in de vraag), en de duurtest tegen de PLC (er staat nog geen serienummer in de log).

## Opbouw deel 3: fout melden, terug naar een fase, todo's per fase, telefoon als camera (12-11-2026)

Voorstel Sjoerd Quist deel 3. Besluit gebruiker 12-11-2026: **iedereen mag terugzetten**; wens tijdens het bouwen: de
foto maken met de telefoon, "interactief als het kan". Scripts (door de gebruiker te draaien):
`ProductOpbouwDeel3_MariaDB.sql` (tabel `ProductOpbouwBlokkades`, `ProductTodo.FaseStapID`, FileStoreType 331 en 332) en los
daarvan `ProductStatusTestVervalt_MariaDB.sql`. Zonder het eerste script werkt alleen Terug naar een fase (dat heeft
geen script nodig); Fout melden en de todo's per fase verschijnen pas daarna (`HeeftBlokkadesAsync`, `HeeftFaseAsync`).

- **Terug naar een fase** (`OpbouwLijst`, knop in de actieve fase, of onder de lijst als alles af is): keuze uit de
  afgeronde hoofdfases + verplichte reden. `IOpbouwRepository.ZetTerugAsync` zet alleen `Klaar = 0` (en
  `Overgeslagen = 0`) voor die fase, alle fases erna en alles eronder; `KlaarOp`/`KlaarDoor` blijven staan, zodat bij
  de stap "eerder: datum · naam" staat. (Een vinkje met de hand weghalen maakt ze wel leeg, zoals voorheen.) Historie:
  "Terug naar fase n · naam (x vinkjes vervallen): reden", fase = de doelfase. Was het exemplaar gereed (`_isGereed`:
  status bevat `Productie:GereedStatus` of is gelijk aan `Productie:OkStatus`; StatusKort is "OK", dus alleen op
  "Gereed" testen klopte nooit), dan gaat de status naar `Productie:BezigStatus` (standaard "In productie").
- **Fout melden** (blokkade; iets anders dan status FAILED = definitief afgekeurd): `OpbouwBlokkade` in
  `Models/Opbouw.cs`, tabel `ProductOpbouwBlokkades` (per exemplaar, met de hoofdfase; null bij een type zonder fases).
  Zolang er een open staat is de opbouw van dat exemplaar **op slot**: afvinken (ook server-side in `Vink`), todo's
  afvinken, Fase klaar, Overslaan en Product gereed. Rode balk boven de lijst met ✔ Oplossen…: verplichte tekst wat
  er gedaan is, foto's, en "Daarna": verder in de actieve fase of meteen terug naar een eerdere fase. Opgeloste fouten
  staan onderin hun fase (melding, oplossing, 📎 foto's). Historie met uitkomst mislukt/geslaagd en de fase. Foto's:
  FileStore **StoreType 332** (`OpbouwStore.Blokkade`, MasterID = BlokkadeID), naam begint met "fout " of
  "oplossing ". Producten: ⚠ in de exemplarenlijst (`GeblokkeerdeExemplarenAsync`, geladen met de todo-telling).
  De blokken Programmeren en testen (ExemplaarWerk) kijken **niet** naar het slot.
- **Telefoon als camera**: `Services/FotoBrug.cs` (singleton, alles in het geheugen: `FotoVraag` met een Guid, `Open`,
  `Sluit`, `Zoek`, `NieuwsteVan(werknemer)`, `LeverAsync`, event `Gewijzigd`; ook `QrSvg.Maak` met ZXing).
  `Components/FotoVak.razor` (pc): miniaturen met ✕, "📎 Kies foto…" en "📱 Met telefoon" = vraag openen + QR-code
  naar `mobiel/foto?v=<id>` (`Nav.ToAbsoluteUri`, dus het adres waarmee de pc de app open heeft). De foto's blijven in
  de lijst `Fotos` van de aanroeper (`FotoStuk`: naam, JPEG-bytes, voorbeeld als data-URL) tot die ze opslaat; sluiten
  van het vak sluit de vraag. `Components/Pages/MobielFoto.razor` (`/mobiel/foto`, tegel 📷 Foto op MDE mobiel): toont
  de vraag van de QR-code, of zonder QR de nieuwste vraag van dezelfde werknemer, en luistert naar `Gewijzigd` (een
  nieuwe vraag op de pc verschijnt vanzelf). Foto in de browser verkleind (2000 px, voorbeeld 360 px) zoals MobielBon.
  De aanroepen van de brug komen binnen op de verbinding van de telefoon: FotoVak gaat eerst naar zijn eigen scherm
  (`InvokeAsync`). Herbruikbaar voor andere schermen die foto's willen.
  **Ook in het factuurvenster** (wens gebruiker 12-11-2026, na de geslaagde test met de fout-foto):
  `<FotoVak AlleenTelefoon="true" OpNieuweFoto="FotoVanTelefoon" />` onder het sleepvak (alleen met `MagInvoeren`).
  `AlleenTelefoon` = alleen de knop "📱 Foto met telefoon" en de QR-code; `OpNieuweFoto` geeft elke foto meteen door
  in plaats van hem in `Fotos` te zetten. `FactuurVenster.FotoVanTelefoon` maakt er een `GekozenBestand` van met de
  naam "factuur foto <datum tijd>.jpg" (telt zo als de factuur zelf) en loopt dezelfde weg als een gekozen bestand
  (`NaToevoegen`, afgesplitst uit `BestandenGekozen`: bewaren bij een bestaande factuur, in beeld, uitlezen als de
  factuur nog leeg is). FotoVak wacht niet op de aanroeper: de telefoon mag door zodra de foto is aangekomen, ook als
  het uitlezen nog loopt. Getest lokaal met een tweede tabblad als telefoon en een getekende proeffactuur: foto in de
  lijst en het voorbeeld, 5 velden uitgelezen via Bedrock, telefoon klaar in ruim 2 s; niets opgeslagen. Niet getest:
  een echte telefoon, een tweede foto (bijlage), en een bestaande factuur (dan wordt de foto direct opgeslagen).
- **Todo's per fase**: `ProductTodo.FaseStapId`/`Fase` ("4 · Kalibratie", zelfde subquery als de historie),
  `MaakAsync(..., faseStapId)`, `ZetFaseAsync`, `KopieerAsync` neemt de fase mee (doelen zijn van hetzelfde type). In
  `OpbouwLijst` staan de punten van een fase onder de stappen (chip "todo"), met "＋ Todo voor deze fase" in elke
  geopende fase (ook een latere). Open punten van de actieve fase houden **Fase klaar** tegen; Overslaan mag, met een
  waarschuwing. Afvinken in de lijst kan in de actieve of een afgeronde fase; op de tab Todo altijd. Tab Todo: keuze
  Fase bij het invoeren en per punt van het exemplaar zelf (`ProductNameId` als parameter); todo-overzicht toont de fase.
- **Status TEST vervalt**: de app zette TEST nergens zelf. Het script zet de exemplaren op TEST (12-11: 14 × MPR-1,
  4 × MPR-CAB-CA2) naar PROD met een historieregel en geeft de status `Vervallen = 1`; `GetStatussenAsync` laat
  vervallen statussen weg uit de keuzelijsten (`HeeftStatusVervallenAsync`).
- Lokaal getest met alles in het geheugen (scratchpad `d3_tijdelijk.py`: opbouw-repository in het geheugen, historie en
  statuswijziging naar de console, `ProductTodo__Geheugen=true`, `Filestore__Pad=REPLACE_x`): fout melden met een foto
  vanaf een tweede tabblad als telefoon (QR-adres), het slot, oplossen met terug naar fase 2, terug-paneel, todo in
  een fase (houdt Fase klaar tegen), tab Todo, licht en donker. **Niet getest**: de MySql-versies van blokkades en
  todo-fase (tabel/kolom bestonden nog niet; de fase-subquery is lezend gecontroleerd), foto's echt opslaan en tonen,
  de route zonder QR (zelfde werknemer op pc en telefoon; lokaal is er geen aanmelding), een echte telefoon, de ⚠ in
  de lijst met echte gegevens, en beide scripts.
- **Documenten bij een opbouwstap: StoreType 331** (`OpbouwStore.Stap`). Dat was 330, maar 330 is van de
  bezoekverslagen (`BezoekVenster.StoreTypeBezoek`, in `FileStoreType` "Bezoekverslag"): een document bij stap 7 zou
  ook bij bezoekverslag 7 staan. Op 12-11-2026 stonden er geen bestanden met 330 of 331 (lezend gecontroleerd), dus er
  is niets verhuisd. 331 komt in `FileStoreType` met `ProductOpbouwDeel3_MariaDB.sql`; **zonder dat script faalt een
  document toevoegen bij een opbouwstap op de foreign key**. Niet getest (zou in de filestore schrijven).

## MDE mobiel: menu in twee lagen en het echte logo (12-11-2026)

Wens gebruiker. `Components/Pages/Mobiel.razor` heeft drie adressen: `/mobiel` (startscherm: Gebouwbeheer, Bestellen,
Foto, Bonnetje), `/mobiel/gebouwbeheer` (Verlichting, Zonwering, Compressor, Alarm) en `/mobiel/bestellen` (Scannen naar
batch, `scannen?van=mobiel`). Welk menu er staat komt uit het adres (`Menu`); het is één pagina zonder parameters, dus
Blazor tekent hem bij wisselen van adres **niet vanzelf opnieuw**: de pagina luistert naar `Nav.LocationChanged` (zonder
dat bleef het startscherm staan onder het nieuwe adres). Een nieuwe functie = één tegel in het juiste menu; een tegel
kan een regel uitleg hebben (`<small>`). De onderliggende pagina's hebben bovenaan `a.mobiel-pad` terug naar hun menu
(licht/zonwering/compressor/alarm → Gebouwbeheer; bon/foto → Menu); Scannen toont met `?van=mobiel` "‹ Bestellen" in
plaats van "‹ Batch". `MobielLayout`: linksboven `wwwroot/logo-mde.png` (zoals de zijbalk van de grote app), in donker
op een wit vlakje omdat de letters MDE zwart zijn. Lokaal bekeken op telefoonformaat, licht en donker.

## Bestellingen: prijzen bijwerken uit de factuur, met AI (13-11-2026)

Wens gebruiker: de prijzen van een bestelling kunnen bijwerken aan de hand van de factuur die al binnen is, met een
knop en de AI. Geen script, geen instelling (Bedrock moet ingesteld zijn, zoals voor de andere AI-onderdelen).

- **Knop** ✨ *Prijzen bijwerken uit de factuur…* onderaan de tab Facturen (`Bestellingen.razor`, uit als Bedrock niet
  is ingesteld of er geen regels zijn) -> **`Components/FactuurPrijzenVenster.razor`**. Eén leesbaar bestand (PDF of
  afbeelding) bij de gekoppelde facturen: meteen lezen; meer: eerst kiezen (ook "← Andere factuur" na afloop).
- **`Services/FactuurPrijsLezer.cs`** (singleton): `BedrockClient.LeesBeeldAsync` met de factuur én de bestelregels als
  JSON (regel_id, artikelcode, omschrijving, MDE-nummer, aantal, prijs, korting). De AI koppelt zelf (de leverancier
  gebruikt vaak eigen nummers) en geeft per regel_id: factuurregel, aantal, stuksprijs (bruto, ex btw), prijs_per (bv.
  100), korting_procent, regeltotaal, zeker; plus "niet_op_bestelling" (vracht, toeslagen) en opmerkingen. `Ontleed`
  (los te toetsen, scratchpad `d22toets`): onbekende en dubbele regel_id's vallen weg, prijs wordt gedeeld door
  prijs_per, korting 0 = geen. `FactuurPrijsRegel.Klopt` = aantal × netto ≈ regeltotaal.
- **Vergelijking**: per bestelregel prijs nu (met korting), op de factuur, verschil netto per stuk en op de regel.
  Vanzelf aangevinkt = wijkt af, AI zeker, rekent rond (of niets na te rekenen), factuur in EUR en niet incl. btw.
  "Gelijk" (er staat al een echte prijs en netto scheelt minder dan een halve cent) en "niet op de factuur" zijn grijs.
  Een ander aantal op de factuur wordt genoemd; het aantal op de bestelling verandert niet.
- **Opslaan**: `IBestelRepository.PrijzenBijwerkenAsync(orderId, regels, door, factuur)`: één transactie, per regel
  alleen `Grossprice per VE`, `Discount` (breuk, null = geen) en `Totalprice` (`Orderregel.Bereken`), en één regel in
  Log_Orderchanges (groep `Prijs`) met oud -> nieuw per regel (afgekapt op 500 tekens). Daarna laadt het scherm de
  regels en de lijst opnieuw. Mag in elke status (de factuur komt na het bestellen) en door iedereen die regels mag
  bewerken; de prijs bij het artikel zelf wordt niet aangepast.
- **Zelf koppelen en koppelen op volgorde** (later op 13-11, na de eerste echte poging van de gebruiker op PO-17536,
  WoTech: de factuur noemt alleen "3D print part" met eigen itemnummers, in dezelfde volgorde en aantallen als de
  bestelling; de AI vond niets). Nu geeft de AI **alle** factuurregels terug (`FactuurRegelGelezen`: Nr, Tekst, aantal,
  prijs, RegelId of null, Koppeling "nummer"/"omschrijving", Zeker); vracht en correcties blijven ongekoppeld
  (creditregels zijn niet `Bruikbaar` en worden in `Ontleed` altijd ontkoppeld, ook als er een artikelnummer van ons
  in staat). Wat de AI niet koppelt, koppelt het programma zelf: **`FactuurPrijsLezer.KoppelOpVolgorde`** geeft de nog
  open bestelregels, in volgorde, elk de eerstvolgende vrije bruikbare factuurregel met hetzelfde aantal; alleen als
  ze zo allemaal een regel vinden (anders niets). De AI zelf is gevraagd dat niet te doen (in de test weigerde hij het
  ook met de opdracht erbij). Zulke regels (`OpVolgorde`) krijgen een oranje waarschuwing en staan **niet** vanzelf aan.
  In het venster heeft elke bestelregel een keuzelijst **Regel op de factuur** met alle bruikbare factuurregels
  (`KiesRegel`): zelf gekozen = aangevinkt als de prijs afwijkt; een factuurregel hoort bij hooguit één bestelregel
  (hij gaat bij de andere weg). Onder de tabel staat wat op de factuur staat en nergens aan gekoppeld is.
  Getest: `d22toets` (ontleden en zes gevallen van koppelen op volgorde) en lokaal op PO-17536 (4 van 4 op volgorde,
  de twee correctieregels ongekoppeld, zelf een andere regel kiezen).
- Getest: `d22toets` (alles ok); lokaal op een echte bestelling met twee facturen: kiezen, lezen via Bedrock (de AI
  vond de juiste regel, zag korting 50% tegenover 65% op de bestelling, +171,90, en meldde dat de andere regel niet op
  deze factuur staat), de vergelijking. **Niet getest**: het opslaan zelf en de logregel (stond in de test uit), een
  factuur met prijs per 100, in een andere valuta of als afbeelding, en een bestelling met veel regels.

## Bestellingen: tab Facturen, gereed melden, miniaturen en telefoonnummers (13-11-2026)

Vier wensen van de gebruiker op één dag, allemaal in `Components/Pages/Bestellingen.razor`. Geen script, geen instelling.

- **Tab Facturen (n)** naast Documenten: de inkomende facturen die aan de bestelling gekoppeld zijn, **voor iedereen**
  (besluit gebruiker). `IBestelRepository.FacturenAsync(orderId)` -> `BestelFactuur` (Facturen_Orders_Link +
  FacturenInkomend, per factuur één regel met de gekoppelde bedragen opgeteld); de bestanden per factuur via
  `WnRepo.GetBestandenAsync(1, factuurId)` (filestore soort 1). Bestand = het gewone voorbeeldvenster, ↗ = `bestand/<id>`
  in een nieuw venster (soort 1 mocht iedereen die aangemeld is al openen, `MagBestand` in Program.cs).
  Geladen bij het kiezen van een bestelling (`LaadFacturen`), dus het aantal staat in de tab.
  **Later dezelfde dag (wens gebruiker): alleen een voorbeeld, met miniaturen.** De tabel is vervangen door dezelfde
  tegels als de tab Documenten (`Mini(d)`, één tegel per factuurbestand: miniatuur, factuurnummer, datum, bedrag op deze
  bestelling, chip betaald/open; een factuur zonder bestand krijgt een lege tegel). Klikken opent alleen het
  voorbeeldvenster; de link naar Inkomende facturen in de tegel en de ↗ naar een nieuw venster zijn **bewust weg**:
  vanuit Bestellingen kijk je alleen. Wel (wens gebruiker, daarna): in het voorbeeldvenster van een factuur krijgt
  `Ik.MagFinancien` (Directie en Finance) de knop **🧾 Inkomende facturen ↗** = `financien/facturen?factuur=<id>` in
  een nieuw venster (`Facturen.razor`, `FactuurParam`: opent meteen het factuurvenster, ook buiten de periode van de
  lijst). Daarvoor heeft `BestandVoorbeeld` een optionele `Knoppen` (RenderFragment, in de kop vóór Downloaden);
  `VoorbeeldFactuur()` zoekt de factuur bij het getoonde bestand.
- **Gereed melden** (Access: Order main form, Volgende bij status 4): knop **Gereed ▸** bij Wacht op levering
  (`BestelFlow.MagNiet` blokkeert status 4 niet meer; `HeeftKnoppen` t/m status 4). Volgende opent een venster met de
  vraag uit Access "Wil je alle geleverde aantallen aanpassen aan wat besteld is?" en de regels die nog openstaan
  (`IOntvangstRepository.RegelsAsync`, zonder toeslag/correctie): **Ja** / **Nee, alleen gereed melden** / Annuleren;
  staat er niets open, dan alleen "Gereed melden". `IOntvangstRepository.GereedMeldenAsync(orderId, door, gelijk)`, één
  transactie: bij Ja per open regel een rij in OrderItemsDelivered (pakbon **999** zoals Access, daar staan er al ruim
  29.000 van; Remark "Gereed gemeld: gelijk aan besteld"), dan Status 6, Delivered date/by, `AllesIsGeleverd` alleen als
  er niets meer openstaat, en een regel in Log_Orderchanges. **Geen voorraadmutatie** (Access maakte die hier ook niet;
  Ontvangst wel). Alleen vanuit status 4. Is de bestelling daarna compleet en is de besteller/NotifyTo iemand anders,
  dan de melding in de bel en (als gevraagd) de mail: `Services/GeleverdMelding.cs` (nieuw, scoped), waar de code uit
  `Ontvangst.razor` (`MeldCompleet`) naartoe is verhuisd; Ontvangst gebruikt hem nu ook.
- **Tab Documenten**: tegels (`doc-tegels`) met een miniatuur in plaats van een tabel: afbeelding = het bestand zelf,
  PDF = een verkleind `iframe` op `bestand/<id>#toolbar=0&view=FitH` (de bovenkant van de eerste pagina; er is geen
  PDF-tekenaar op de server), de rest alleen de bestandssoort (Word/Excel zouden bij het openen van de tab allemaal
  door LibreOffice moeten). Klik = voorbeeldvenster. Het vlak (`tabvlak`, ook om de tab Facturen) is minimaal 22rem
  hoog, zodat de regels lager blijven staan.
- **PO-nummer kopiëren** (wens gebruiker, later op 13-11): knopje ⧉ naast de titel (`po-kopieer`, `KopieerNummer`) zet
  "PO-<id>" op het klembord via `window.mdeKopieer` (App.razor) en toont anderhalve seconde een vinkje. Lokaal getest:
  het klembord bevatte daarna het nummer.
- **Telefoon in het blok Leverancier**: `IBestelRepository.LeverancierBereikAsync` -> `LeverancierBereik`
  (Relations.telephone / telephone_mobile, en Contacts.Telefoon / Mobiel per contact); getoond als `tel:`-link onder de
  leverancier en onder de gekozen contactpersoon. Geladen in `LaadStandaard`.
- Getest lokaal op de echte gegevens (alleen lezen, testpatches): tab Facturen (2 facturen, bestanden, licht en donker),
  de link naar Inkomende facturen, de miniaturen (13 PDF's; ze verschijnen na een paar tellen), het gereed-venster met
  22 open regels (het schrijven stond in de test uit), de leesvraag van de open regels op de database, het
  telefoonnummer met bel-link. **Niet getest**: het gereed melden zelf (boeken, status, logregel), de melding en mail
  daarna, Ontvangst na het verhuizen van de mailcode, een afbeelding of Word-bestand als tegel, en de tab Facturen
  zonder het recht Financial (factuurnummer zonder link).

## Bestellingen: lijst Niet doorgezet, en Verkooporders naar Projecten (13-11-2026)

Verzoek (via de gebruiker): een extra controle zodat bestellingen niet op "bestellen" blijven staan, waardoor er geen
factuur aan gekoppeld kan worden. Gemeten (alleen lezen): 108 bestellingen langer dan 14 dagen op **Aanmaken**
(status 0; staan niet in de keuzelijst bij het koppelen van een factuur, alleen via zoeken) en 70 op **In bestelling**
(status 3; koppelen lukt daar wel, 26 van de 37 uit 2026 hebben al een factuur, maar er is nooit op Volgende gedrukt;
bijna niets is via de app gemaild, dus de vraag "Nu op Besteld zetten?" komt zelden). Besluit gebruiker: een
**persoonlijke lijst** van wat langer dan twee weken op een van beide staat, als **tegel bij Bestellingen**, PO's te
openen in een nieuw venster. (Een herinnering in de bel of iets bij het koppelen zelf is voorgesteld, niet gekozen.)
Sinds 19-11-2026 opent de **hele regel** de bestelling (wens gebruiker): `tr.rij-link` met `a.rij-doel::after` over de
regel (app.css), dus nog steeds een echte link (nieuw venster, middelklik, Ctrl+klik) en geen script. Herbruikbaar voor
andere lijsten; nadeel: tekst in zo'n regel is niet meer te selecteren en de wolkjes van de cellen vervallen.

- `IBestelRepository.NietDoorgezetAsync(dagen, bestellerId?)` en `AantalNietDoorgezetAsync` -> `HangendeBestelling`
  (Models/Bestelling.cs). Status 0 of 3, besteller = `Created by`. "Sinds" = bij Aanmaken de aanmaakdatum, bij In
  bestelling `Approved2 date` ?? `Approved1 date` ?? `Request date` ?? aanmaakdatum (die velden worden gezet bij het
  verlaten van een stap). Erbij: aantal regels, aantal gekoppelde facturen (`Facturen_Orders_Link`), gemaild
  (`MailAangemaakt`). Grens: `BestelFlow.NietDoorgezetDagen` = 14.
- **Pagina `Components/Pages/NietDoorgezet.razor`** (`/bestellingen/niet-doorgezet`): eigen bestellingen per status (In
  bestelling eerst), kolom "Let op" (er is al een factuur / al gemaild / geen regels), dagen rood boven 60.
  `Ik.MagFinancien` krijgt een keuzelijst: Mijn bestellingen, Iedereen (per besteller, meeste bovenaan) of één collega.
  PO-nummer = `bestellingen?order=<id>` in een nieuw venster. Alleen lezen. Opmaak van Te laat betaald (`telaat-tabel`).
- **Tegel**: `Menu.cs` Bestellingen ▸ Inkoop ▸ **Niet doorgezet**. `Module.razor` kan nu een regel onder een tegel
  tonen (`_onder`, adres -> tekst, klasse `tegel-sub`): bij Bestellingen "n van jou" als de ingelogde werknemer er
  heeft (één telling per keer dat de modulepagina opent).
- **Verkooporders** staat nu in het menu bij Projecten ▸ Offertes en calculaties (wens gebruiker); de groep Verkoop
  bij Bestellingen is weg. Het adres blijft `/bestellingen/verkooporders`.
- Getest lokaal op de echte gegevens (alleen lezen, testpatch voor rechten): Iedereen (178 bestellingen, 22
  bestellers), één collega (per status), de link naar de bestelling, de tegels bij Bestellingen en Projecten.
  **Niet getest**: de eigen lijst en "n van jou" onder de tegel (lokaal geen ingelogde werknemer), en de weergave
  zonder het recht Financial/Directie.
- De lijst bevat ook oude rommel (Aanmaken vanaf 2018, In bestelling vanaf 2019): opruimen is annuleren of doorzetten.

## Importeren uit andere bestelling: terug naar de zoekresultaten (13-11-2026)

Punt van Tim: na het kiezen van een bestelling in Importeren ▸ Uit andere bestelling waren er alleen Annuleren (venster
dicht) of de kleine link "andere bestelling kiezen"; hij moest dan opnieuw zoeken. Nu in `ImportBestellingVenster.razor`:
knop **← Terug naar de zoekresultaten (zoektekst)** boven de opties en **← Andere bestelling** in de voet naast
Annuleren (`AndereBestelling`: zoektekst `_zoek` en lijst `_orders` blijven staan); de net bekeken bestelling krijgt in
de lijst een gele regel (`_laatstBekeken`, klasse `ib-bekeken`). Opnieuw openen van het venster wist de zoektekst niet
meer (zolang de pagina openstaat). De oude link is weg.

## Punt als decimaalteken in invoervelden (13-11-2026)

Melding gebruiker: in een bestelregel werd een prijs 2.02 opgeslagen als € 202,00. Oorzaak: `Schoon` in
Bestellingen.razor haalde elke punt weg (Nederlands: punt = duizendtal). Hetzelfde zat in Artikelen (prijs invoeren),
`VeldRaster.ZetGetal` (getalvelden in formulieren, o.a. de kop van een bestelling) en `Instellingen.BewaarGetal`. Nu
gaan die allemaal via **`Services/Bedragen.cs` (`Bedragen.Lees`)**: beide tekens aanwezig = het laatste is het
decimaalteken; alleen een komma = decimaal; alleen een punt = decimaal, **behalve** als het een duizendtal lijkt
(precies drie cijfers achter elke punt en een getal ervoor van 1-3 cijfers dat niet 0 is: "1.250", "12.500.000"). Dus
2.02, 12.5 en 0.125 zijn decimaal; 1.250 is 1250. Twee punten = altijd duizendtal. Getoetst met een rekenproef
(scratchpad `d35toets`). Nieuwe invoervelden: gebruik `Bedragen.Lees`, niet zelf punten weghalen.

## Uitgaande facturen: factuur en bijlage bekijken (13-11-2026)

Wens gebruiker: in Uitgaande facturen de factuur en de bijlage als voorbeeld zien, met twee knopjes. Onder het blok
Documenten in het zijpaneel: **📄 Factuur** en **📎 Bijlage** (`UitgaandeFacturen.razor`, `ToonFactuurPdf(bijlage)`).
- Verstuurd en de PDF staat in de filestore (soort 5): die wordt getoond in het gewone `BestandVoorbeeld` (de bijlage =
  de nieuwste PDF met `_Attach` in de naam, de factuur = de nieuwste zonder). Dat is wat de klant kreeg.
- Anders (nog niet verstuurd, of de PDF ontbreekt): ter plekke gemaakt met `FactuurPdfService` (`LaadAsync`,
  `FactuurHtml`/`BijlageHtml`, `NaarPdfAsync`), dezelfde code als het verstuurvenster; er wordt niets opgeslagen. Getoond
  in het nieuwe **`Components/PdfVoorbeeld.razor`** (bytes als blob via `mdeBlob`, met Downloaden), met achter de naam
  "voorbeeld, nog niet verstuurd". Geen uren op de factuur = melding dat er geen bijlage is.
- Getest lokaal op de echte gegevens (alleen lezen): een niet-verstuurde factuur (factuur en bijlage gemaakt en
  getoond) en een verstuurde (bewaarde PDF). **Niet getest**: Downloaden uit het voorbeeld van een gemaakte PDF.
- **Edge sluit af voordat de PDF er staat** (gevonden bij deze test, Edge 157 op de ontwikkel-pc): `msedge.exe
  --headless=new --print-to-pdf` gaf meteen exitcode 0 en de PDF verscheen pas een paar tellen later (een
  achtergrondproces maakt hem af). `FactuurPdfService.NaarPdfAsync` keek direct na het afsluiten en gaf dan "Edge heeft
  geen PDF gemaakt". Nu `WachtOpPdfAsync`: wachten (hooguit 30 s) tot het bestand er is, niet meer groeit en te lezen
  is. Geldt voor alles wat via deze functie gaat: facturen, offertes, orderbevestigingen, pakbonnen en verzendlabels.
  Op de server was het (nog) niet gemeld; daar kan een oudere Edge draaien.

## Te laat betaald: dagelijkse melding en overzicht (13-11-2026)

Wens gebruiker: één keer per dag voor Directie en Finance een overzicht van facturen die nog niet betaald zijn (te
laat), en ze in een nieuw venster kunnen openen. Besluiten (gevraagd): **uitgaande** facturen, en als **melding in de
bel** (geen mail). Geen script en geen eigen tabel.

- **`Services/TeLaatFacturen.cs`**: `TeLaatFacturen.LaadAsync` = dezelfde facturen als de knop "Te laat" op Uitgaande
  facturen (verstuurd, niet betaald, `Overdue > 0`) zonder oninbaar (`VerkoopFactuurRegel.TeLaat`), met wat er al binnen
  is (`IFactuurBetalingRepository.OntvangenAsync`) -> `TeLaatFactuur` (Open, Vervaldatum, Dagen). `Meldtekst` en
  `MoetNu` (werkdag, vanaf het uur, nog niet gedaan vandaag) zijn los te toetsen (scratchpad `d15toets`).
- **`TeLaatWaker`** (BackgroundService, kijkt elke 10 minuten): maakt de melding (Soort `telaat`, OrderID = aantal
  facturen) voor iedereen in dienst met Financial of Directie (`IMeldingRepository.WerknemersMetRechtAsync`, nieuw) en
  geeft `MeldingSignaal`. Niets te laat = geen melding. "Vandaag al gedaan" volgt uit de tabel Meldingen
  (`VandaagGemaaktAsync`, nieuw: een melding van die soort sinds middernacht, van wie dan ook), dus een herstart
  stuurt niet opnieuw. Instellingen `TeLaatFacturen:Aan` en `:Uur` (7); de sectie mag ontbreken. **In Development
  staat hij standaard uit**, anders zet een lokale testversie meldingen in de echte database.
- **Bel** (`MeldingBel`): `telaat` -> link `financien/te-laat` (nieuw venster, zoals de andere meldingen), icoon ⏰.
- **Pagina `Components/Pages/TeLaat.razor`** (`/financien/te-laat`, menu Financiën ▸ Facturen ▸ Te laat betaald; alleen
  `Ik.MagFinancien`): per klant (meeste open bovenaan), per factuur datum, vervaldatum, dagen (rood boven 30), BV,
  omschrijving (met herinnering/proforma), incl. btw, ontvangen, open; totaalregel. Factuurnummer =
  `financien/uitgaande-facturen?factuur=<nummer>` in een nieuw venster; 📄 = `bestand/<id>` (filestore soort 5: de
  nieuwste PDF met `_Invoice` in de naam, anders de nieuwste PDF; per factuur opgezocht nadat de lijst er staat).
- **Uitgaande facturen**: `?factuur=<nummer>` (`FactuurUitUrl`) opent zonder datumfilter met het nummer in het zoekvak
  en die factuur gekozen in het zijpaneel.
- Getest: de rekenregels (`d15toets`, alles ok); lokaal de pagina op de echte gegevens (alleen lezen: 26 facturen,
  7 klanten, licht en donker), de link naar een factuur, de PDF-links; de twee nieuwe leesvragen op de database (4
  ontvangers). **Niet getest**: de waker zelf (het maken van de meldingen, het moment), de melding in de bel en het
  openen daarvandaan (lokaal geen ingelogde werknemer), het menu-item met een echt recht.
- Opgevallen in de gegevens: 13 van de 26 zijn facturen aan MDE Holding B.V. uit 2023 (management fee, ruim 1000
  dagen); die staan nooit op betaald. Niet uitgesloten: dat is een keuze van de gebruiker.

## Factuur versturen: venster dicht en een melding met OK (13-11-2026)

Wens Edwin: na het mailen van een factuur een pop-up dat het gelukt is, met OK, en het venster meteen dicht.
`FactuurVersturenVenster.Afronden(kop, gelukt)` sluit nu altijd (`Sluit()`) en roept daarna `mdeGelukt` aan (nieuw in
`App.razor`: dezelfde dialoog als `mdeBevestig`/`mdeMelding` met optie `goed` = groen, klasse `bevestig-box goed`; wacht
niet op OK). Voorheen: een groene regel in het venster, 0,8 s, dan dicht; en bij een fout bij het bewaren bleef het
venster open (met de knop Mail versturen nog actief, dus kans op een tweede mail). Nu ook dan dicht, met de oranje
`mdeMelding` "…, maar let op" en wat er misging (ook in het logboek). Geldt ook voor "Alleen opslaan als verstuurd"
en voor het versturen vanuit Verkooporders (zelfde venster). De orderbevestiging (`OrderbevestigingVenster`) is niet
aangepast. Getest lokaal met een tijdelijke patch (bewaren en op verstuurd zetten overgeslagen) via Alleen opslaan:
venster dicht, groene melding, OK. **Niet getest**: een echte mail, en de melding bij een fout.

## Orderbevestigingen uit de inkooppostbus (12-11-2026)

Wens gebruiker: wat vroeger een VB-programmaatje deed (de inkoopbox scannen op "PO-xxxxx" en de orderbevestiging als
document bij de bestelling zetten). Besluiten: postbus `inkoop@mde-automation.nl`, **alleen koppelen** (niets
uitlezen), de eerste keer drie maanden terug en daarna bijhouden, simpel houden. Script (gebruiker):
`InkoopBevestigingen_MariaDB.sql`. Staat standaard **uit**: aanzetten in appsettings, sectie `InkoopBevestigingen`
(`Aan`, `Postbus`, `Minuten` 15, `Vanaf` leeg = drie maanden terug, `Label` "EverythingApp/Bevestiging").

- **`Services/InkoopBevestigingOphaler.cs`** (BackgroundService, zelfde opzet als `FactuurInboxOphaler`; MailService
  is scoped, dus per ronde een scope). Gmail-zoekopdracht: `-label:"…" -in:sent -in:drafts -in:spam -in:trash
  after:<vanaf>`: alles wat binnenkwam, ook als het al in een map staat, maar niet onze eigen bestelmail (daar staat
  het PO-nummer ook in). Per ronde hoogstens 6 × 50 berichten; de eerste drie maanden komen dus over meerdere rondes.
  Elk bekeken bericht krijgt het label; er wordt niets verwijderd of verplaatst.
- **PO-nummer** (`PoHerkenning`): "PO" + hooguit drie scheidingstekens + 4 tot 6 cijfers (PO-18544, PO 18544,
  PO18544, P.O. 18544, PO#18544, po_18544), niet midden in een woord en niet het begin van een langer getal
  (PO 4500087158 is van de leverancier); **een los getal zonder PO telt niet**. Eerst het onderwerp, dan de namen van
  de bijlagen, dan de tekst: de eerste plek die iets oplevert telt. De bestelling moet bestaan en in de tijd passen
  (aangemaakt hooguit 400 dagen vóór en 2 dagen na de mail).
- **Koppelen**: alle PDF's van het bericht (ook een PDF in de tekst zelf) naar FileStore soort 4
  (`BestelVelden.StoreTypeOrder`, MasterID = Order-id), dus op Bestellingen ▸ Documenten; "Door" is leeg (de service).
  Een bestand dat er met dezelfde naam al staat komt er niet nog eens bij. Meerdere PO-nummers in één bericht: bij
  elke bestelling. De bestelling zelf (status, leverdatum) verandert niet.
- **Tabel `InkoopBevestigingen`** (een regel per bericht dat ertoe doet; ook het vangnet tegen dubbel verwerken):
  uitkomst `gekoppeld`, `geenpo` (wel een PDF, geen PO-nummer), `onbekend` (PO-nummer dat niet bestaat, met PDF),
  `geenbijlage` (bestelling gevonden, geen PDF), `genegeerd`. Een bericht zonder PO-nummer én zonder PDF wordt niet
  vastgelegd.
- **Overzicht**: Bestellingen ▸ knop **📥 Bevestigingen (n)** (`Components/InkoopBevestigingenPaneel.razor`; n = wat je
  zelf moet bekijken: `geenpo` en `onbekend`). Daar: PO-nummer typen + Koppelen (`KoppelMetDeHandAsync` haalt het
  bericht opnieuw op), Negeren, ↻ Nu ophalen, de stand van de laatste ronde, en een link naar de bestelling.
- Getest: `PoHerkenning` met 21 voorbeelden (scratchpad `d13toets`); het overzicht lokaal met
  `InkoopBevestigingen__Geheugen=true` (voorbeeldregels): tellen, filter, Negeren, link naar de bestelling.
  **Niet getest**: alles wat de postbus raakt (lokaal is `Google:ServiceAccountJson` leeg): de zoekopdracht, het
  label, de bijlagen ophalen, opslaan in de filestore, met de hand koppelen; de echte tabel en het script; en of
  inkoop@ een echte gebruiker is (een groep kan het serviceaccount niet openen).

## Artikelvenster: grote foto, geen leeg vlak (12-11-2026)

Melding gebruiker (vergrootglas bij een artikel in Bestellingen): de foto was klein en het venster had een groot leeg
vlak. `Components/ArtikelVenster.razor` + app.css. Twee oorzaken: (1) `.cmdk-overlay` is een flexrij zonder
`align-items`, dus het venster werd uitgerekt tot de volle hoogte: `.artikelvenster` heeft nu `align-self: flex-start`
(zo hoog als de inhoud, max 86vh). (2) Verderop in app.css staat een tweede `.av-foto` (9 x 7 rem, van het
voorraadscherm) die de foto klein hield: de regels van het venster beginnen nu met `.artikelvenster`. De foto staat
over de volle breedte (venster 56rem, foto max 26rem hoog, `object-fit: contain`) met de omschrijving eronder; klik =
de foto in een nieuw tabblad. Lokaal bekeken in Bestellingen (artikel 56466: foto 864 x 416 in plaats van ca. 140 breed).

## Projectmappen op de projectenschijf (3-12-2026, verzoeken Peter)

Commits `fdc503d`, `ce7dc0f`, `8ecf27a`. **Niets hiervan is in de browser of tegen de echte projectenschijf getest**;
alleen het kopiëren van de sjabloonmap is in een proefmap getoetst (13 controles).

- **`Services/Mappenlezer.cs`** (singleton) is de enige plek die mappen op de schijf leest of maakt, en alleen onder
  de hoofdmap(pen) `Projectmappen:Hoofdmap` (`;`-gescheiden). Ontbreekt de instelling, dan geldt
  `\\172.16.1.4\data\Projects` (`StandaardHoofdmap`); een lege instelling zet alles uit (`Hoofdmappen.Count == 0`).
  `Binnen(pad)` weigert alles buiten de hoofdmap en elk pad met `..`. Nieuwe functies die een pad van de gebruiker
  aannemen moeten daar doorheen.
- **Relaties ▸ Opties ▸ Projectmap** (alleen bij een klant): kolom `Relations.Projectmap`
  (`RelatieProjectmap_MariaDB.sql`, gedraaid op 3-12-2026). Kiezen met `Components/MapKiezer.razor`, die server-side
  bladert (`SubmappenAsync`); een browser geeft het pad van een gekozen map niet door.
- **Projecten ▸ Nieuw project**: vinkje "Map met de standaard structuur aanmaken" (standaard aan, alleen als de kolom
  en een hoofdmap er zijn). `MaakProjectmapAsync(klantmap, ProjectmapNaam(nummer, omschrijving))` kopieert de
  sjabloonmap (`Projectmappen:Sjabloon`, standaard `@New project\ProjectNr ProjectName` onder de hoofdmap) naar
  `<klantmap>\<nummer> <omschrijving>`. Bestaat de map al: niets; er wordt nooit overschreven of verwijderd. Heeft de
  klant geen map, dan opent `MaakProject` eerst de MapKiezer, bewaart de keuze bij de klant en roept zichzelf opnieuw
  aan; annuleren = geen project. Mislukt de map, dan bestaat het project wel en zegt de melding waarom. Zonder klant
  geen map. De service heeft schrijfrechten op de projectenschijf nodig.
- **Knoppen rechts van de projecttabs** (`.pr-knoppen`, `order: 99` in de flex-rij):
  - **📁 Folder**: `ZoekProjectmapAsync(klantmap, nummer)` = de map onder de klantmap waarvan de naam met het nummer
    begint en het teken erna geen cijfer is. Toont `Components/ProjectMap.razor` als "tab" `FolderTab`: bladeren binnen
    de projectmap (`InhoudAsync`), bestanden via `/projectmap/bestand?pad=` in Program.cs (pdf, plaatje, tekst in de
    browser, de rest als download; alleen ingelogd). **Besluit Peter: iedereen mag de projectinhoud zien**, dus geen
    apart recht. Alleen lezen.
  - **📅 Planning**: `planning?rij=<eerste rij van _planRijen>`; het tabblad Planning (mijlpalen) bestaat daarnaast nog.
  - **🗂 Activity board**: het board met `ProjectId` van dit project uit `GetBoardsAsync()` (aantal open op de knop);
    boards van werkorders tellen niet mee.
  - Bij een **werkorder** staan Planning en Activity board ook (commit `1a1d900`): `_planRijenWo` en het board met
    `WerkorderId` van die werkorder (`_boardWo`). Geen Folder bij de werkorder.
  - Zonder map, planning of board is de knop grijs en zegt het wolkje waarom.
- **Klantfilter onthouden**: `mdeOpslag` sleutel `proj-klant` (per browser). Lezen kan pas na de eerste render, dus
  `ZetOnthoudenKlant` wacht tot zowel `OnInitializedAsync` klaar is (`_initKlaar`) als de opslag gelezen is; niet bij
  `?project=`. Relaties zet bij het openen de cursor in het zoekvak (`_zoekVak`).

## Cursor meteen in het invoerveld, op elk scherm (4-12-2026, wens Peter)

Commit `80181e0`. `wwwroot/focus.js`, één script voor de hele app, geen code per pagina. Na het wisselen van scherm
(`history.pushState`/`replaceState` zijn omwikkeld, plus `popstate` en het laden) zoekt het tot 3,5 s elke 150 ms in
`main.inhoud` een zichtbaar tekstveld (`type` text of search, niet uitgeschakeld, binnen beeld) en zet de cursor erin
(`preventScroll`). Volgorde: een veld met `data-focus`, dan het zoekveld ("zoek"/"search" in type, klasse of
voorbeeldtekst), dan het eerste tekstveld. `data-geen-focus` sluit een veld uit.
- Het doet niets als de cursor al in een veld staat (een scherm met eigen `FocusAsync` gaat voor), na een klik of toets
  van de gebruiker, op een aanraakscherm (`pointer: coarse`, anders springt het schermtoetsenbord open), en als alleen
  de query verandert (zelfde `pathname`, bv. `?project=`).
- Valt de cursor op een scherm verkeerd: geef het goede veld `data-focus` of het verkeerde `data-geen-focus`.
- Lokaal nagemeten (script, geen echt toetsenbord) op Broodjes, Bestellingen, Artikelen, Wiki, Service, Planning,
  Offertes (komt in het filter Klant, het eerste veld) en Ureningave (omschrijving van de lege regel). Niet elk scherm
  is langsgelopen.

## Verlof: meer maanden, bladeren met het wiel, aanvraag verslepen (4-12-2026)

Commit `80181e0`. `Components/Pages/VerlofPagina.razor`, `Services/Verlof.cs`, `wwwroot/verlof.js`, `wwwroot/wiel.js`.
- **Zoom** (punt van Freek): `_aantal` maanden naast elkaar (`Zooms` 1, 2, 3, 6, 12; onthouden met `mdeOpslag`
  `verlof-maanden`, teruggezet in `OnAfterRenderAsync`). De kalender is één grid met alle dagen van `_maand` tot
  `_maand.AddMonths(_aantal)`; bij meer maanden een regel `.vl-maanden` met de maandnamen. Klassen op `.vl-kalender`:
  `vl-meer` (2+), `vl-smal` (meer dan 3: alleen de datum van de maandag), `vl-jaar` (meer dan 6: geen dagtekst). Bij 12
  maanden is een dag ca. 4 punten breed op 1900.
- **Bladeren**: de pijlen gaan altijd één maand (besluit Peter, ook bij meer maanden). Muiswiel op de balk
  (`.vl-maandkop`) of op de dagenregel = een maand per tik; in de kalender zelf alleen met Shift (`Wiel(e, altijd)`,
  180 ms rust tussen twee stappen).
  **Valkuil:** `@onwheel:preventDefault` werkt niet, want Blazor luistert op het document en de browser behandelt een
  wiel-luisteraar daar als passief. Daarom `wiel.js`: een niet-passieve luisteraar die het wiel tegenhoudt op alles met
  `data-wiel-vast`. Dat kenmerk is ook elders te gebruiken.
- **Verslepen** (wens Peter): een aanvraag met status Aangevraagd, door de aanvrager zelf of wie mag goedkeuren
  (`MagSlepen`). De blokjes krijgen dan `data-vl-id`, `data-vl-d` (dag in beeld), `data-vl-v` en `data-vl-t` (eerste en
  laatste dag van de aanvraag, geteld vanaf de eerste dag in beeld). `verlof.js`: linkerrand van de eerste dag = begin,
  rechterrand van de laatste dag = eind, de rest = geheel; een kader `.vl-sleepkader` toont de nieuwe plek; Esc breekt
  af; niet bewogen = een gewone klik (het venster). Loslaten roept `[JSInvokable] VerlofVersleept(id, dagenVan,
  dagenTot)` aan -> `Verlof.VerschuifAsync(id, van, tot)`: alleen als hij nog openstaat, zelfde controles als aanvragen
  (minstens een werkdag, geen overlap met eigen ander verlof via `ControleerOverlapAsync`, dat de aanvraag zelf
  overslaat); de halve dagen blijven zoals ze waren. Melding in de bel: verschuift de aanvrager, dan naar de
  beoordelaars; verschuift een ander, dan naar de aanvrager.
- Lokaal testen zonder de database: `Verlof__Geheugen=true` (proefregels, geen meldingen). Zo getest: zoom, wiel en
  alle drie de sleepvormen, nagespeeld met scripts. **Niet getest:** met een echte muis, tegen de echte database, de
  melding in de bel, en een geweigerde verschuiving bij overlap.

## Verbeterverzoeken: status geparkeerd en aantallen per status (4-12-2026, wens Peter)

Commit `80181e0`. `VerzoekStatus.Geparkeerd` ("geparkeerd", past in VARCHAR(12), geen script): tussen bezig en gedaan in
`Alle`, chipje `s-paars` (nieuw in app.css), telt niet als open (`IsOpen` ongewijzigd), eigen filter, en de indiener
krijgt een bericht in de bel (`BerichtAanIndiener`: nu bij gedaan, afgewezen en geparkeerd). Een geparkeerd verzoek kan
de indiener niet zelf intrekken (dat kan alleen bij open). Achter het zoekvak (`.verbeter-zoek`, 13rem) staan de
aantallen per status (`.verbeter-tellers`, over alle verzoeken, los van filter en zoektekst); een klik zet Tonen op die
status, nog een klik terug naar Open. De tellers zijn lokaal bekeken; de status zelf is niet op een verzoek gezet.

## Projecten: tabblad Open bestellingen (3-12-2026, punt van Arie)

Commit `9fc03f1`. Tab `OpenTab` in `Projecten.razor` (alleen op projectniveau, met het aantal regels op de tab):
`IOntvangstRepository.OpenVoorProjectAsync(projectId)` geeft `ProjectOpenRegel`s: bestelregels waar besteld meer is dan
geleverd (`OrderItemsDelivered`), met dezelfde regels als Ontvangst (bestelling in status 4 of 5, geen toeslag of
correctie, niet gewist). Een regel hoort bij het project via zijn eigen werkorder (`Orderitems.Workorder-ID`), anders
via die van de bestelling. Gesorteerd op de afgesproken leverdatum; rood als die voorbij is; de PO linkt naar
`bestellingen?order=`. Concepten en bestellingen die op goedkeuring wachten staan er niet bij.
**Let op de gegevens:** bij oudere projecten staat veel open dat nooit is afgeboekt (3-12-2026: project 21760 230
regels, 223159 176). De query is tegen de database gedraaid; de tab is niet in de browser bekeken.
**Miniaturen** (commit `b940f8e`): `ProjectOpenRegel.ArtikelId` (`Orderitems.MDE_ID`), per regel `img.best-mini`
(`artikelfoto/{nr}`) en bij aanwijzen de grote foto `.opbd-groot`, zoals in Bestellingen (`_fotoGroot`). Lokaal bekeken.

**Volledige breedte** (zelfde commit, wens Peter): `.page` heeft geen `max-width` meer (was 1900px), voor de hele app.
Andere schermen zijn niet op een extra breed venster bekeken.

## Tools ▸ See Electrical: een .sep-project bekijken (3-12-2026, proef, verzoek Peter)

Commit `9fc03f1`. `Components/Pages/SeeElectrical.razor` (`/tools/see-electrical`) + `Services/SeeElectricalLezer.cs`.

- Een `.sep` is een **Access-database (Jet 4)** met een vast wachtwoord van SEE Electrical, voor alle bestanden gelijk.
  Dat staat in `appsettings.json` (`SeeElectrical:Wachtwoord`, buiten Git; leeg in het voorbeeldbestand) en **nooit in
  code, commits of chat**. Peter heeft op 3-12-2026 toestemming gegeven het te gebruiken om eigen bestanden
  alleen-lezen te openen.
- Lezen gaat met `System.Data.OleDb` en de ACE-provider (`Microsoft.ACE.OLEDB.16.0`, anders `12.0`), `Mode=Read`. Op
  de server is daarvoor de **64-bits Access-driver** nodig (Office of de losse "Access Database Engine"); ontbreekt
  hij, dan zegt het scherm dat. **Of hij op de server staat is niet bekend.**
- Het scherm: `InputFile` in een sleepvlak (`.see-vlak`, het invoerveld ligt onzichtbaar over het hele vlak, dus
  slepen werkt vanzelf). Het bestand gaat in stukken naar `%TEMP%\mde-see-electrical\<guid>.sep`, wordt gelezen en
  meteen weer verwijderd; er wordt niets bewaard. Grens 1 GB.
- Wat de lezer doet (indeling uit de aantekeningen van een collega, skill "wasbox-schema", `sep-format.md`; die staat
  niet in de repo): `Component` + `ComponentText` (160030 functie, 160040..160048 typen, 160101 lengte, 160200
  kabelsamenstelling), `Connection` → `Content` voor de bladen (kastbladen, DrawingType 1100, krijgen een K),
  `DeviceLocation.FullDevLoc`, en de stuklijst uit `AllTypes` (de telling van SEE zelf) met de omschrijving uit
  `_Types`. Alleen componenten die op een blad staan; zonder code en zonder "-" vooraan = potentiaal of signaal en
  telt niet mee; een lege code komt uit de naam (`-200W3` = W); dezelfde naam op dezelfde locatie is één regel.
  `Content.Page` telt per tekeningsoort en is dus niet uniek.
- **Getoetst** met een proefprogramma op één echt bestand (59 MB, 334 bladen: 0,6 s). **Niet getest:** het uploaden
  via de browser en het slepen. **Nog niet gebouwd:** koppeling met Artikelen (typen herkennen via de aliassen), en
  een bestand rechtstreeks uit de projectmap openen.
- **14-12-2026 (wens Menno): alleen de schema's, sorteren, leverancier, CSV.** SEE telt in `AllTypes` ook wat alleen
  op een kastblad (`Content.DrawingType` 1100) staat; een regelaar staat in het schema op `=PBS+Infeed` en in de kast op
  `=CC`, dus twee componenten en dubbel geteld. `AllTypes` heeft geen bladverwijzing. De lezer telt daarom zelf
  (`SepOverzicht.Tellingen`, `SepTelling(Type, Waar, Aantal, AlleenKast)`): per `Component.Counter` met een type
  (160040..160048) die op een blad staat, behalve componenten met een `Connection.ObjectType` 19500 (de losse kabels,
  zoals M12-kabels; die slaat SEE ook over, kabels met ObjectType 11500 telt hij wel). Getoetst op het proefbestand:
  eigen telling alle bladen 3.743 stuks tegen 3.737 van SEE, 176 van de 179 typen en 651 van de 654 plekken gelijk
  (afwijkend: NX-SID800, NX-SOD400, PTCB E1 24DC/1-8A NO; reden niet gevonden). Alleen schema: 3.166 stuks, 577 alleen
  op een kastblad (waarvan ook echte kastdelen: wartels, kabeldoorvoeren, eindsteunen).
  Scherm: vinkje **Kastbladen meetellen** (standaard uit, geldt voor beide tabbladen; `SepComponent.OpSchema`),
  kolomkoppen sorteren (`Kop`, `Sorteer`, `Op`; cijfers als getal, leeg achteraan), kolom Leverancier
  (`_Types.Supplier` naar `_Supplier.Name`; `SepOverzicht.Leveranciers`), stuklijst **Per type / Per functie / locatie**,
  knop **CSV** (`mdeBestand.download`; alle regels van het open tabblad met zoekwoord en volgorde, puntkomma, BOM).
  De kolom "Functie / locatie" is `FullDevLoc`; de functietekst (160030) heet nu Omschrijving.
  De import in de materiaallijst (`MateriaalImporteren.UitSee`) gebruikt nu ook `Tellingen` zonder `AlleenKast`
  (geen keuze in het venster); de plek blijft geschreven als "=A1 +K1". Wie de kastdelen (wartels, eindsteunen) op de
  lijst wil, voegt ze met de hand toe. Getest in de browser met het proefbestand (upload gescript); niet door Menno.

## Alle pop-ups te verslepen aan hun kop (15-12-2026, wens Peter)

De sleepafhandeling in `App.razor` ("Popups verplaatsen aan hun kop") gold alleen voor vensters met `verplaatsbaar` +
`sleepkop` (een stuk of tien). Nu voor **elk venster in een `.cmdk-overlay` met een kop** (`.bijlagekop`, `.kiezer-kop`
of `.sleepkop`): het venster is het kind van de overlay waar de kop in zit. Niets per scherm aangepast.
- Slepen alleen aan de kop; `button, a, input, select, textarea, label, .tabs` in de kop blijven gewoon werken.
- Het venster gaat pas los na 4 pixels bewegen (een klik of dubbelklik verplaatst niets); dan `position: fixed`, de
  breedte vastgezet en `data-verplaatst`. De kop blijft in beeld (boven niet weg, links/rechts 120 px zichtbaar).
- Dubbelklik op de kop haalt de inline stijl weg: terug in het midden. Een venster dat opnieuw opent staat weer in het
  midden; er wordt niets onthouden.
- Niet: aanraken (`pointerType touch`), smaller dan 700 px, `.mobiel-overlay`, `.voorbeeld-laag`, en een overlay met
  `data-niet-verplaatsbaar`. Het zoekvenster van Ctrl+K heeft geen kop en doet dus niet mee.
- De grijze laag blijft: je kunt lezen wat eronder staat, niet erin klikken. Formaat wijzigen zit er niet in.
- app.css: `cursor: move` op de kop binnen een overlay.
Getest lokaal: het mailvenster van een bestelling met echte muisbewegingen versleept (breedte blijft, velden werken),
dubbelklik zet het terug; het venster "In regels…" (`.kiezer-kop`) met gescripte muisgebeurtenissen. Niet getest: de
andere ruim honderd vensters, en een venster waarvan Blazor zelf een `style` op het buitenste element zet.

## Bestelmail: eigen tekst en "Als concept in Gmail" (15-12-2026, punt van Freek; beide op verzoek van Peter)

`Components/BestelMailVenster.razor`.
- **Eigen tekst**: tekstvak boven Melding (`_eigenTekst`); komt onder de openingszin en boven de tabel
  (`BestelMail.Html(..., eigenTekst)`), met regeleinden. Alleen voor deze mail: niet bewaard bij de bestelling en niet
  op de officiële inkoopopdracht (PDF).
- **📝 Als concept in Gmail**: naast Versturen, alleen met een eigen postbus (`Postbus?.Eigen`, dus niet op een
  werkplek). `Versturen(alsConcept: true)` bouwt dezelfde mail met bijlagen en zet hem met
  `MailService.MaakConceptAsync` (nu ook met `ingebed` voor het logo) in Concepten. Een concept mag zonder ontvanger.
  **Besluit: een concept telt als gemaild**: `MailVerstuurdAsync` met de logtekst "als concept in Gmail gezet voor …",
  melding en aanhef worden bewaard en de officiële inkoopopdracht komt bij de documenten. Het slotscherm zegt dat en
  heeft een link naar de concepten. Gooit iemand het concept weg, dan klopt de markering niet.
- Getest lokaal: het venster geopend op een echte bestelling, eigen tekst getypt, staat in het voorbeeld boven de
  tabel. **Niet getest:** het concept zelf en versturen (lokaal is er geen postbus; de conceptknop is dan verborgen).

## Offertes: "Per project" en "Zoeken" samengevoegd (15-12-2026, punt van Freek)

`OffertesPagina.razor` had links twee tabbladen; in "Per project" vond het projectveld `Q224040-03` niet. Nu één
zoekvak (`_zoek`) met de filters Maker en Status en het vinkje "Alleen projecten met offertes"; daaronder de projecten
en de offertes van het gekozen project, zoals het was. `LaadProjecten()` zoekt projecten op nummer/omschrijving en op
klant (`ProjectenAsync` twee keer) en voegt de projecten toe van offertes die passen (`ZoekAsync`: offertenummer,
omschrijving). Met een filter op maker of status blijven alleen projecten met zo'n offerte over. Een offertenummer
(`OfferteNrVorm`: Q224040-03, 224040-3, met of zonder Q en voorloopnul) zoekt het project en opent die offerte.
Offertes van het gekozen project die niet bij de zoekopdracht passen staan lichter (`of-nietgevonden`, `_gevonden`).
Het maker-filter staat nu standaard op alle makers (in het oude tabblad Zoeken stond het op jezelf).
Getest lokaal (alleen lezen): `Q224040-03` en `224040-3` openen de offerte, `224040` geeft het project met drie
offertes, `blue sun` geeft drie projecten. Niet getest: de filters op maker en status, en een nieuwe offerte maken.

## Bestellingen: Enter naar de volgende regel (15-12-2026, punt van Leon)

`wwwroot/regelenter.js` (scripttag in `App.razor`): in een `<table data-enter-omlaag>` gaat Enter naar dezelfde kolom
op de volgende regel, Shift+Enter een regel omhoog; het veld wordt eerst verlaten (Blazor bewaart en tekent zo nodig
de nieuwe lege regel), daarna krijgt het veld eronder de focus met de inhoud geselecteerd. Gaat er een venster open
(`.cmdk-overlay`, bijvoorbeeld de keuze uit meer artikelen), dan blijft de focus daar. Alt+Enter (artikel zoeken) en
Ctrl+Enter blijven zoals ze waren. Nu alleen op de regels van een bestelling (`Bestellingen.razor`). Leon noemde ook
"of door naar het prijsveld": gekozen is de volgende regel; Tab gaat naar het volgende veld.
Getest lokaal op een bestaande bestelling zonder iets te wijzigen (gescripte toetsen): 0:2 → 1:2 → 2:2, Shift terug,
prijs → prijs eronder, geen wijziging bewaard. Niet getest: een code echt invullen op de lege regel (dat schrijft).

## Kaartje van het Activity board koppelen aan een exemplaar (15-12-2026, punt van Kees)

Keuzes van Peter: het gekoppelde kaartje telt bij het exemplaar als **open TODO**, er komt een **historieregel als het
kaartje klaar is**, en vanaf het exemplaar kun je een **nieuw kaartje maken met boardkeuze**. Het kaartje blijft de
enige plek waar het punt wordt bijgehouden; er wordt geen `ProductTodo` aangemaakt.
- Database: `ActivityBoard_Producten_MariaDB.sql`, tabel `ActivityBoardActProducten` (ActiviteitID, ProductID,
  GekoppeldDoor, GekoppeldOp, GemeldStatus; FK op de activiteit met ON DELETE CASCADE). Gedraaid door Peter op 15-12-2026
  (nagekeken: de tabel staat er, nog leeg). Zonder
  de tabel werkt alles door; op het kaartje en bij het exemplaar staat dan de naam van het script.
- `Services/ActProducten.cs` (singleton, eigen dienst naast `IActivityBoardRepository`): `PerBoardAsync`,
  `VanProductAsync`, `OpenPerExemplaarAsync` (kaartjes die niet in een Klaar-status staan), `ZoekAsync` (PN-code,
  serienummer, of type + serienummer), `KoppelAsync`, `OntkoppelAsync`, `BijStatusAsync`.
- **Historie:** `BijStatusAsync(activiteitId, titel, status, door)` schrijft bij een Klaar-status per gekoppeld
  exemplaar één regel "Kaartje #n opgelost: titel" (`VoegHistorieToeAsync`; uitkomst geslaagd bij Opgelost, mislukt bij
  Wordt niet opgelost, neutraal bij Geannuleerd). `GemeldStatus` voorkomt een tweede regel voor dezelfde status; gaat
  het kaartje weer open, dan wordt hij leeg. Aangeroepen na elke statuswijziging: `MenuStatus`, slepen
  (`VerplaatsAsync`), het paneel (`StatusGewijzigd`), de API, en bij het koppelen van een kaartje dat al klaar is.
  **Een kaartje dat verwijderd wordt geeft geen historieregel** (de koppeling verdwijnt mee).
- Activity board (`ActivityBoard.razor`): regel **Producten** in het paneel onder Extern (labels met link naar het
  exemplaar en ×, zoekveld; één treffer koppelt meteen), label ⚙ op het kaartje. `LaadProducten` loopt mee met
  `LaadAfbeeldingen`.
- Producten: `Components/ProductKaartjes.razor` bovenaan `ProductTodoTab`: lijst (status, #nummer en titel als link
  naar `activityboard/{board}?kaart={id}`, board, ✕ = ontkoppelen), "ook wat klaar is", **+ Kaartje** (titel + board;
  het laatst gekozen board in `mdeOpslag` `prod-kaart-board`; het kaartje komt in Voorstel) en **Bestaand koppelen…**
  (`ZoekActiviteitenAsync`). Alleen kaartjes op boards die de gebruiker mag zien (`ActToegang`). `Producten.razor`
  telt de open kaartjes op bij `_todoOpen` (stipje in de lijst en "Todo (n)").
- Niet gedaan: kaartjes van onderdelen meetonen bij het product waar ze in zitten (de gewone TODO's doen dat wel) en
  het Todo-overzicht over alle producten.
- **API en skill (15-12-2026, vraag Peter "is de skill voor Gerard ook aangepast?"):** `ActivityBoardApi.cs` kent de
  velden `extern` (tekst, null = weg) en `producten` (lijst met "PN000988" of "MPR-1 93"; vervangt de lijst) bij POST
  en PATCH, buiten `Lees` om (`LeesExtern`, `LeesProducten`, `ZetProducten`; `extern` is een C#-woord, vandaar
  `externTekst`). Lezen: `Activiteit.Producten`, gevuld in `LaadAsync` van de MySQL-repository. `ActivityBoard-API.md`
  en `Skills/mde-activity-board/SKILL.md` bijgewerkt; collega's halen de nieuwe skill op via de download in de app.
  Alleen gebouwd: de API is niet aangeroepen (lokaal is er geen sleutel).
- Met `ActivityBoard:Geheugen` staan de koppelingen in het geheugen en komt er **geen** historie (de kaartjes bestaan
  dan niet in de database). Getest in die modus: kaartje gemaakt vanaf exemplaar 93 van MPR-1-Firstbatch, "Todo (1)",
  label en regel Producten op het kaartje, tweede exemplaar erbij gezocht, status Opgelost: bij het exemplaar 0 open,
  1 klaar. **Niet getest:** alles tegen de echte tabel (bestaat nog niet), dus ook de historieregel niet.

## Kalender met weeknummers voor alle datumvelden (14-12-2026, punt van Marc de Kock; weeknummers wens Peter)

`wwwroot/kalender.js` (`window.mdeKalender`, scripttag in `App.razor`), opmaak `.mde-kalender` / `.mk-*` in app.css.
De kalender van de browser kan geen weeknummers tonen, vandaar een eigen pop-up: maand met maandag als eerste dag,
links de kolom **wk** (klik = de maandag van die week), vandaag met een rode rand, gekozen dag blauw, knoppen Vandaag
en Leegmaken. Toetsen: pijltjes, PageUp/PageDown, Home/End, Enter, Esc. Sluit bij een klik ernaast, schuiven of
een ander venster. Geen schaduw (huisstijl).
- `Components/NlDatum.razor` (het gedeelde veld dd-mm-jjjj): knopje 📅 naast het veld roept `mdeKalender.open` aan; de
  keuze komt via een verborgen veld (`.datumkiezer`, `@onchange="Gekozen"`) terug.
- Gewone `<input type="date">` (30 stuks in 19 schermen, o.a. Activity board): **niet per scherm omgezet maar in één
  keer**. app.css verbergt het kalenderteken van de browser en zet een eigen teken rechts in het veld; kalender.js
  vangt een klik op de rechter 26 pixels en F4 / Alt+pijl-omlaag, en zet de keuze in het veld met een `input`- en
  `change`-gebeurtenis (Blazor ziet hem). `min` en `max` worden gevolgd; `required` = geen Leegmaken. Een veld (of
  iets erboven) met `data-geen-kalender` houdt de kalender van de browser.
- Getest: Beheer ▸ Bedrijfsvakantie (echte klik op het teken, week 28 gekozen: veld 6-7-2026 en de regel rekent
  mee; F4, pijltjes, PageDown, Esc; focus terug in het veld), Bestellingen ▸ Opties (alleen geopend, licht en donker).
  ISO-weken nagerekend (2026 heeft week 53; 30-12-2024 = week 1). Niet bekeken: de andere schermen, in een pop-up
  onderaan het scherm, en Firefox (daar blijft het teken van de browser staan).

## Bestellingen: "Besteld door" onthouden (14-12-2026, wens Peter)

Het filter wordt per browser onthouden (`mdeOpslag`, sleutel `best-besteld-door`) en teruggezet zodra de lijsten en de
opslag er allebei zijn (`PasBesteldDoorToe`). Niet als het scherm op een bestelling opent (`?order=`, `?jlc=`). ✕ bij
het zoekvak wist het filter en dus ook wat onthouden is. Getest lokaal (alleen lezen): Marc de Kock gekozen, scherm
opnieuw geopend, filter staat er weer; op "iedereen" gezet is het vergeten.

## Planning: bedrijfsvakantie als lichtrode band (14-12-2026, punt van Freek; per jaar in beheer op wens van Peter)

- `Services/Bedrijfsvakantie.cs` (singleton): `Standaard(jaar)` = week 30 t/m 33 (maandag t/m zondag, ISO-weken) en
  25 december t/m 1 januari; `JaarAsync(jaar)` geeft de eigen periodes van dat jaar of anders de standaard;
  `TussenAsync(van, tot)` voor de Planning; `BewaarAsync(jaar, lijst)` vervangt het jaar (lege lijst = terug naar de
  standaard). Een periode hoort bij het jaar waarin hij begint. De hele tabel wordt in één keer gelezen en onthouden
  tot er iets bewaard wordt. Met `Planbord:Geheugen` blijft alles in het geheugen.
- Tabel `Bedrijfsvakanties` (`Bedrijfsvakantie_MariaDB.sql`, gedraaid op 15-12-2026; nog leeg, dus overal de standaard). Zonder de tabel geldt overal de
  standaard en staat het beheerscherm op alleen-lezen met de naam van het script.
- `Components/Pages/BedrijfsvakantieBeheer.razor` (`/beheer/bedrijfsvakantie`, Beheer ▸ Instellingen): jaar kiezen,
  periodes (naam, eerste en laatste dag), + Periode, Standaard terugzetten, Opslaan. Geen recht nodig (zoals de andere
  tabellen in Beheer).
- Planning: `VakantieBanden()` in `PlanbordPagina.razor` tekent per periode een `<i class="plb-vakantie">` in de kop
  (met wolkje) en in elke rij, achter de balken; zonder weekenden in beeld tellen alleen de werkdagen. Een wijziging
  in beheer komt via `Bedrijfsvakantie.Gewijzigd` meteen in open planningen.
- Niet gedaan: de vakantie telt niet mee bij het schuiven van balken en staat niet in Verlof of de werkdagentelling.
- Getest in geheugenmodus: standaard 2026 (20-7 t/m 16-8 en 25-12 t/m 1-1), een periode aangepast en bewaard, band in
  de planning op de goede plek (6 werkdagen van 130). Niet tegen de echte database.

## Activity board: extern toewijzen (14-12-2026, wens Leon; keuze Peter: klant + vrije naam)

Een activiteit kan naast de toegewezen werknemers ook **extern** toegewezen worden (de klant pakt het punt op).
- Database: `ActivityBoard_Extern_MariaDB.sql` (kolom `ActivityBoardActiviteiten.Extern` VARCHAR(100), NULL = niemand).
  Gedraaid op 15-12-2026. Zonder de kolom werkt het board gewoon; bij Extern staat dan de naam van het script
  (`ExternAanwezigAsync`, zelfde opzet als Benodigde tijd).
- `Activiteit.Extern` (vrije tekst), bewaard met `ZetVeldAsync(id, "Extern", ...)`; `ActBoard.KlantNaam` = de relatie
  van het board, anders de klant van het project (van de werkorder), gevuld in `LaadAsync` van de MySQL-repository
  (in geheugenmodus leeg: de knop vult dan het woord "Klant" in).
- Scherm: in het paneel de regel **Extern** onder Toegewezen aan (tekstvak, knop "+ Klant: <naam>" of "× Leegmaken"),
  label 🏢 op het kaartje en in de tabel, filter "Extern (klant e.d.)" bij Toegewezen aan ("Niemand" = geen persoon en
  niet extern), kolom Extern in Naar Excel. De API geeft `extern` mee bij lezen; schrijven via de API kan nog niet.
- Geen melding of mail naar de externe partij; "Mijn activiteiten" verandert niet.
- Getest in geheugenmodus (kaart gemaakt, klant gezet, label, filter). Niet tegen de echte database (kolom bestaat nog
  niet), dus de klantnaam uit het project en het bewaren in MariaDB zijn niet gezien.

## Bestellingen ▸ Besteld / openstaand (14-12-2026, wens Leon; apart scherm op verzoek van Peter)

`Components/Pages/BesteldeOnderdelen.razor` (`/bestellingen/onderdelen`, menu Bestellingen ▸ Rapporten; `?project=<id>`
opent meteen op dat project). Nagebouwd naar de Access-schermen `OrdersBesteldeOnderdelen` en
`OrdersOpenstaandeOnderdelen` (`VBA_Source/Form_Orders*Onderdelen.bas`): links klant/project zoeken (eerste 200), rechts
de bestelregels van het project met de keuze **Besteld / Openstaand**, werkorders en leveranciers als knoppen (meer
tegelijk), zoeken en CSV. Alleen lezen.
- `IOntvangstRepository.BesteldVoorProjectAsync`: bestellingen in status 1 t/m 6 (zoals Access; niet Aanmaken, niet
  geannuleerd), zonder toeslag- en correctieregels, ook wat al geleverd is; `ProjectOpenRegel.Status` = omschrijving
  uit `OrderState`. Deelt de query met `OpenVoorProjectAsync` (`ProjectRegelsAsync(projectId, alles)`).
- **Openstaand** = de bestaande regel van Ontvangst en Projecten ▸ Open bestellingen (status 4 of 5, besteld meer dan
  geleverd). Access nam hier status 1 t/m 5: een bestelling die nog op goedkeuring wacht, staat bij ons dus alleen
  onder Besteld. De koppeling tussen de twee lijsten gaat op PO + artikel + omschrijving (het record heeft geen
  regel-id).
- Niet nagebouwd: de aftekenlijst en de nacalculatierapporten die in Access op hetzelfde scherm stonden; meer projecten
  tegelijk kiezen.
- **15-12-2026 (wens Peter):** de werkorders staan niet meer als knoppen rechts maar als lijst links onder het project
  (`WerkorderLijst()`: alle werkorders van het project uit `IProjectRepository.GetWerkordersAsync`, met het aantal
  regels; klik = aan of uit, meer tegelijk; zonder regels lichter). PO, status, werkorder en leverdatum hebben
  `bo-vast` (één regel, `width: 1%`); de omschrijving krijgt de rest. Getest op 224042: 20 werkorders, -04 gekozen =
  806 regels, -04 en -09 = 822. Het tabblad Open bestellingen bij Projecten is ongewijzigd.
- Getest lokaal tegen de echte database (alleen lezen) op project 224042: 3.456 regels besteld, 63 openstaand,
  werkorder- en leverancierkeuze, CSV (download gestubd). Niet door Leon bekeken.

## Verborgen: nieuwjaar (3-12-2026)

`wwwroot/nieuwjaar.js` (commits `ccc3f2d`, `9c18b5b`, bewust met een neutraal bericht en **niet in CHANGELOG.md**:
het is een verrassing). Van 1 t/m 14 januari bij het openen van de app één keer per jaar per browser
(`localStorage` `nieuwjaar-gezien` = jaar) vuurwerk met de wens; klik of Esc sluit. De Windows-instelling
"animaties uit" wordt bewust genegeerd (besluit Peter). De proefknop (dubbelklik op het logo) is op
3-12-2026 weer weggehaald; proberen kan met `mdeNieuwjaar.start()` in de console. Door Peter bekeken: werkt.

## Projecten: tabblad Documenten, zoals in Access (12-11-2026)

Wens gebruiker: het tabblad Documenten uit Access terug, met het bestaande type; alleen bij projecten (werkorders
hadden het in Access niet). `Components/ProjectDocumenten.razor` op Projecten ▸ project ▸ tab **Documenten (n)**
(`DocumentTab`, `TelDocumenten`): lijst (klik = `BestandVoorbeeld`, ⭳, ✕ met bevestiging) en een sleepvak. Geen script.

- **Opslag zoals Access** (`Form_Projects Subform Project`): FileStore **StoreType 20**, MasterID = `Project-Id`. Op
  12-11-2026 stonden er 14 documenten bij 9 projecten (project-id 696 t/m 1768); die staan er dus meteen.
- **LET OP, soort 20 is dubbel gebruikt**: in `FileStoreType` heet 20 "inkomende PO" en Access (en de app:
  `IProjectBudgetRepository.StoreTypePoKlant`) bewaart daar ook de PDF van een PO klant, met MasterID =
  `PO_inkomendID` (145 bestanden, nummers 3 t/m 152). Een project met een nummer dat ook een PO-nummer is zou de
  PDF van die PO tonen. Dat zijn nu alleen de 141 projecten van vóór 2011 (allemaal gesloten; laagste open project is
  403). Daarom `IProjectRepository.IsOokPoKlantAsync(projectId)`: bestaat er een PO klant met dat nummer, dan toont
  het tabblad niets van soort 20, telt het niet en kan er niets bij (uitleg op het scherm).
  **Omgekeerd is er nog geen bescherming**: zodra de PO-nummers een project-id met documenten bereiken (696; bij ruim
  20 PO's per jaar duurt dat tientallen jaren) zou de PO-kant een projectdocument als zijn PDF zien.
- **Eigen soort 21** (verzoek gebruiker later op 12-11-2026): `ProjectDocumenten_MariaDB.sql` voegt FileStoreType 21
  "Projectdocument" toe en zet de bestaande projectdocumenten om (soort 20, er is een project met dat nummer en het
  nummer ligt **boven het hoogste PO-nummer**; op 12-11 de 14 bestanden). Niet "er bestaat geen PO met dat nummer":
  PO 10, 22, 58 en 59 zijn verwijderd maar hun PDF staat er nog, en bij 22, 58 en 59 bestaat ook een oud project.
  Om dezelfde reden kijkt `IsOokPoKlantAsync` naar het bereik (`PO_inkomendID >= project-id`). `IProjectRepository.ProjectDocumentSoortAsync` (`ProjectDocumentSoort.Oud` 20 /
  `.Eigen` 21): **bestaat soort 21 in FileStoreType, dan gebruikt het tabblad alleen 21** (lezen, tellen, toevoegen) en
  vervalt de controle op een PO klant; tot dan werkt alles met 20 zoals hierboven. Het script en de code kunnen dus in
  elke volgorde live. Na het script toont Access deze documenten niet meer op zijn projecttabblad. De PO-kant
  (`StoreTypePoKlant` 20) is ongewijzigd en ziet dan alleen nog PO-PDF's. Gebouwd; het script is niet gedraaid en de
  stand ná het script is niet getest.
- Lokaal bekeken, alleen lezend, tegen de echte gegevens: project 223093 (id 1647) toont zijn 3 documenten uit Access;
  een oud project (id 100) toont de uitleg. **Niet getest**: toevoegen, verwijderen en het voorbeeld (zou in de echte
  filestore schrijven of lezen).

## Projectfoto's vanaf de telefoon (12-11-2026)

Wens gebruiker: eerst een project kiezen, een onderwerp ingeven voor de foto's van die sessie, daarna foto's maken die
het project ingaan. Besluiten: kiezen tussen **werkorder of project** (werkorder staat voor), iedereen die is aangemeld
mag maken en zien, weghalen alleen de maker en Directie, 3000 px, een optionele notitie per foto. Script (gebruiker):
`ProjectFotos_MariaDB.sql` (tabel `ProjectFotos`, FileStoreType **370** Projectfoto). Projecten hadden tot nu toe geen
bestanden in de app: dit is de eerste plek.

- **Opslag**: `Services/IProjectFotoRepository.cs` (MySql, Geen, en `GeheugenProjectFotoRepository` met
  `ProjectFotos__Geheugen=true`: zoeken gaat dan echt, de foto's blijven in het geheugen). Een regel per foto: project,
  eventueel werkorder (een foto bij een werkorder hoort ook bij het project), onderwerp, notitie, `FileStoreID` en een
  klein voorbeeld (`Miniatuur`, MEDIUMBLOB, 400 px). De foto zelf: FileStore soort 370, MasterID = `ProjectFotoID`,
  naam "<nummer> <onderwerp> <datum tijd>.jpg". Voorbeeld via `/projectfoto/{id}/klein` (Program.cs, aangemeld, een dag
  in de cache); groot via `/bestand/{FileStoreID}`.
- **Telefoon**: `Components/Pages/MobielProjectFoto.razor` (`/mobiel/projectfoto`, MDE mobiel ▸ Foto ▸ Projectfoto's).
  Stap 1 werkorder of project: "recent door jou gebruikt" (`IUrenRepository.RecentGebruikteWerkordersAsync` →
  `DoelenVanWerkordersAsync`; bij Project de projecten daarvan) of zoeken op alle woorden in nummer, omschrijving en
  klant (alleen open). Stap 2 onderwerp, met de eerdere onderwerpen van dat project als knop (zelfde schrijfwijze).
  Stap 3 foto's: elke foto meteen opgeslagen (`VoegToeAsync` → `BewaarBestand`; mislukt het bestand, dan gaat de regel
  weer weg), met in de lijst een notitieveld en "Weg". Keuze en onderwerp worden voor vandaag op het toestel onthouden
  (`mdeOpslag`, sleutel `mde-projectfoto`).
- **Grote app**: `Components/ProjectFotoLijst.razor` op Projecten ▸ project ▸ tab **Foto's (n)** (`FotoTab`,
  `TelFotos`): per onderwerp (nieuwste eerst), filter op werkorder, klik = groot, ⭳ downloaden; notitie aanpassen en ✕
  weghalen voor de maker en Directie.
- **Menu**: `/mobiel/fotos` is een derde menu in Mobiel.razor (Projectfoto's, Voor de pc); `/mobiel/foto` heet nu
  "Foto voor de pc" en FotoVak verwijst naar "MDE mobiel ▸ Foto ▸ Voor de pc".
- Getest lokaal op telefoonformaat met `ProjectFotos__Geheugen=true` (scratchpad `d9_tijdelijk.py`: zonder aanmelding
  en zonder filestore): menu, zoeken tegen de echte database (226099-01), onderwerp, twee foto's, notitie, onthouden op
  het toestel, en daarna het tabblad Foto's met de voorbeelden. **Niet getest**: de echte tabel en het script, het
  bestand in de filestore (groot bekijken, downloaden, weghalen), "recent door jou gebruikt" (lokaal geen werknemer),
  een echte telefoon en het donkere thema.

## Calculaties: importeren uit de calculatieboom (12-11-2026, verzoek Edwin)

Een offline calculatie (artifact Calculatieboom, export `{"soort":"mde-calculatieboom","versie":1,"calculatie":{id, meta,
inst, groepen, regels, bevroren}}`) heeft dezelfde opbouw als `Calculaties.Data` (`inst`, `groepen`, `regels`; groep met
`aantal`, `notes`). `CalculatieData.UitExport` (Services/ICalculatieRepository.cs) haalt die drie eruit (een bestand met
alleen de boom mag ook), controleert nummers en groepverwijzingen en geeft de naam uit `meta`. `CalculatieData.Totalen`
rekent kost/verkoop/uren zoals `bereken()` in calculatieboom.html (groepsaantal, `keer`, uitsplitsing, eigen opslag),
zodat de lijst meteen klopt (`MaakAsync`, dan `BewaarAsync` met versie 1). Pagina Calculaties, blok "Nog geen
calculatie": bestand kiezen → samenvatting → Importeren. Alleen bij een offerte zonder calculatie.
**Wissen en exporteren** (wens gebruiker, later op 12-11-2026): `ICalculatieRepository.WisAsync` (alleen concept en
zonder regels in `CalculatieWerkorders`; echt DELETE, geen prullenbak) met knop 🗑 Wissen… in de kop van de pagina
(vraag, daarna staat het blok "Nog geen calculatie" er weer); `GET /calculaties/api/{offerte}/export` geeft het
JSON-bestand (`CalculatieData.NaarExport`, zelfde formaat) via de link ⭳ Exporteren. Kringloop lokaal getest met
Geheugen: importeren → exporteren → wissen → de export weer importeren, zelfde totalen. Getest: bestand van Edwin (M-Pede casepacker cel, 9 groepen, 24
regels, kost 645.894,90, verkoop 1.024.389,31, 3.750 uur; met de hand nagerekend), foute bestanden, en de hele import
lokaal met `Calculaties__Geheugen=true`. Niet getest tegen de echte tabel.

## Uitgaande facturen: eigen mailtekst bij 1e en 2e herinnering (7/8-12-2026, verzoek Edwin)

In het venster Factuur versturen (`Components/FactuurVersturenVenster.razor`) krijgt een factuur met `Herinnering` 1 of 2
een eigen mailtekst; gewoon, 3e herinnering, credit en proforma houden `eInvoiceMailTekst_NL/_EN`.
- `Services/FactuurHerinneringTekst.cs` (statisch, zonder database): `Velden` (de vier kolommen
  `eInvoiceHerinnering1_NL/_EN`, `eInvoiceHerinnering2_NL/_EN` in `General_settings`), `Standaard(kolom)` (de ingebouwde
  tekst; geldt als de kolom leeg is of niet bestaat), `Maak(g, instellingen, eersteHerinnering, naam, vandaag)` en `Vul`.
  Invulvelden: `{fn}`, `{factuurdatum}`, `{bedrag}` (incl. btw, `€ 1.210,00`), `{contact}`, `{herinnering1}`, `{uiterlijk}`
  (vandaag + 7 dagen, vast), `{iban}`, `{bedrijf}`, `{naam}` (`Ik.Naam`).
- `{contact}` = `Relations.InvoiceContactperson1` (`FactuurAdres.Tav`; bij 130 van de 3.348 relaties gevuld). Leeg of een
  afdeling ("Administratie", "Crediteuren…") wordt heer/mevrouw (sir/madam).
- **Datum van de eerste herinnering**: de factuur bewaart alleen de eerste verzenddatum. `EersteHerinneringAsync` neemt de
  vroegste `Toegevoegd` van een filestore-bestand (soort 5, MasterID = factuur) met "1e herinnering" in de naam
  (`FactuurPdfService.Bestandsnaam`). Niet gevonden: "Op {herinnering1}" wordt "Eerder" ("On {herinnering1}" → "Earlier");
  staat het veld elders in de tekst, dan "een eerdere datum".
- Aanpassen: Beheer ▸ Instellingen ▸ tab Facturen, blok Betalingsherinneringen (`Components/Pages/Instellingen.razor`). Een
  leeg vak toont de ingebouwde tekst met "(ingebouwde tekst)"; leegmaken = terug naar ingebouwd. Zonder de kolommen staat er
  dat het script nodig is. Script `Factuur_Herinneringsteksten_MariaDB.sql` (kolommen + de teksten in lege vakken) is op
  8-12-2026 door de gebruiker gedraaid; de vier teksten staan erin (nagelezen).
- De ondertekening in het sjabloon is naam + BV; functie, telefoon en mail komen uit de Gmail-handtekening. De Engelse
  teksten zijn een eigen vertaling. Het openstaande bedrag is altijd het hele factuurbedrag (geen deelbetalingen).
- **Niet in de app getest** (lokaal geen recht Financiën/Beheer): het venster met een 1e/2e herinnering en de tab in
  Instellingen.

## Activity board: bijlagen lezen via de API (7-12-2026, verzoek Gerard)

Aanleiding: kaart 215 verwijst in Details naar "zie afbeelding"; via de API was die niet op te halen. Let op bij een
volgende vraag hierover: er zijn **twee soorten** bijlagen. (1) Afbeeldingen onder een tekstveld van een kaartje:
`Services/ActAfbeeldingen.cs`, tabel `ActivityBoardAfbeeldingen`, filestore-soort 344, met geheugenmodus. (2) Plaatjes en
bestanden bij een onderwerp: filestore-soort 342, MasterID = ProbleemID, zonder eigen tabel (op 7-12 stond er nog geen
enkele in de database).
- `Services/ActivityBoardApi.cs`: `GET /activiteiten/{id}/bijlagen`, `GET /bijlagen/{id}` (id = AfbeeldingID),
  `GET /bijlagen/onderwerp/{id}` (id = FileStoreID; alleen soort 342, zodat de rest van de filestore niet te lezen is), en
  `GET /activiteiten/{id}` geeft `bijlagen` als er iets is. Hulpfunctie `Bijlagen(v, a, d)`: per bijlage `id`, `bij`
  (kaart/onderwerp), `naam`, `type`, `grootte`, `toegevoegdOp`, `toegevoegdDoor`, `adres`; bij een kaartje ook `veld`,
  `titel`, `commentaar`. Twee adressen omdat de twee soorten elk hun eigen nummering hebben. Alleen lezen.
- Uitleg (`GET /api/activityboard`, veld `bijlagen` en de adressen), `ActivityBoard-API.md` en
  `Skills/mde-activity-board/SKILL.md` bijgewerkt; de skill zegt dat Claude de afbeelding ophaalt als een tekstveld
  ernaar verwijst. Collega's halen de nieuwe skill op via de download in de app.
- Getest lokaal (geheugen, met `ActivityBoardApi__Sleutels__0__Sleutel` = een verzonnen sleutel van 32+ tekens en
  `__WerknemerId=1`): uitleg, lege lijst, 404, 401. **Niet getest**: een lijst met een echte bijlage en het bestand zelf
  (lokaal kan er geen afbeelding bij: het uploadadres wil een aangemelde gebruiker).

## Activity board: klaar-kolommen ingeklapt (7-12-2026, voorstel Gerard)

De kolommen van `ActStatus.GroepKlaar` (Opgelost, Wordt niet opgelost, Geannuleerd) staan standaard ingeklapt: per cel
alleen een knop "n kaartjes ▸" (`ab-ingeklapt`), zodat de lopende kaartjes de hoogte van een onderwerp bepalen. Knop in de
kolomkop (`ab-klaarknop`, "▸ tonen" / "▾ inklappen"), `_klaarOpen` + `WisselKlaar` in
`Components/Pages/ActivityBoard.razor`, per pc bewaard als `mdeOpslag "ab-klaar"` (komma-lijst van statuscodes). Met
`FiltersActief` staan de kaartjes er altijd. Getest lokaal: inklappen, openklappen, onthouden na herladen. Niet getest:
slepen naar een ingeklapte cel, donker thema.

## Planning: weekenden, lijnen, Esc (7-12-2026, punten van Freek)

`Components/Pages/PlanbordPagina.razor` en `mdePlan` in `Components/App.razor`.
- **Weekenden** staan standaard niet in de tijdbalk (vinkje, `_weekend`, bewaard als "w" achter het aantal weken in de
  voorkeur). De tijdas rekent in kolommen: `PerWeek` 5/7, `Kol(dagen)`, `DagVan(kolom)`; slepen schuift per werkdag;
  `data-dagen` = kolommen, `data-perweek` voor de browser.
- **Lijnen van afhankelijkheden**: de tekening is zo hoog als de hele lijst en de plekken tellen `scrollTop` mee (ze stonden
  na schuiven naast de balken). Een lijn aanklikken (`gekozenAfh`, brede onzichtbare raaklijn `plb-afhraak`) en Delete =
  `WisAfhPaar` (JSInvokable); Ctrl+Z zet hem terug.
- De vlag van de lineaal is `position: sticky`; het venster van een balk sluit met Esc.
- Getest in geheugenmodus (`Planbord__Geheugen`). Niet getest: rand verslepen, Alt-kopie, lineaal slepen, Ctrl+V,
  meerdere balken slepen.

## Klein, 7-12-2026

- **Artikelen ▸ Samenstelling**: het MDE-nummer is een ovaal dat het artikel toont (`SamenstellingTak.OpArtikel`,
  `ArtikelVenster`), en een filter Alles / INV / Hand (`_stukBron`). Een filter op See kan niet: `ArtikelSamenstelling` kent
  alleen `InventorImport`.
- **Producten**: de keuzelijst Producttype volgt mee na hernoemen, toevoegen of verwijderen van een producttype.
- **Licenties Padplanning**: `PadplanningLicenties.LeesSleutel` herkent een versleutelde sleutel zonder PEM-kop en geeft een
  duidelijke melding. In `appsettings.json` staat bij `Licenties:PadplanningSleutels` voor `mde-mpr-pp-2026` nog de
  versleutelde sleutel; oplossing voor de gebruiker: die regel weghalen, dan vraagt het venster het wachtwoord.

## Offertes: prijzen controleren (7-12-2026)

Tab Materiaal van een offerte: knop Prijzen controleren vergelijkt de regels met de artikelprijzen en werkt de aangevinkte
bij; filter bovenaan (wijkt af, gelijk, zonder prijs, vrije regels, alles) met aantallen; knop Besteld per regel toont de
laatste bestelregels met een link naar de PO. Het artikel staat in een ovaal; een vraagteken koppelt een vrije regel aan
een artikel of maakt een nieuw artikel (`NieuwArtikelVenster`, met Eerder besteld, PO-kolom, eenheid bij de prijs en
knoppen Overnemen; dezelfde uitbreiding in het formulier Nieuw artikel van de Inventor-boom). Miniatuur per artikel.
Offertes hebben geen geheugenmodus: niet lokaal getest.

## Projecten: materiaallijst per werkorder (5-12-2026, stap 1 t/m 5)

Tab Materiaal op een werkorder (`WerkorderMateriaal.razor`, `IMateriaalLijstRepository`, geheugenmodus
`Materiaal__Geheugen`) en op het project (alle werkorders bij elkaar). De oude `ProjectMaterials` blijft "uit voorraad
uitgegeven"; de nacalculatie verandert niet.
- Stap 1: tabellen `MateriaalLijst`, `MateriaalRegel` (`Materiaallijst_MariaDB.sql`): stand per artikel (aangevraagd,
  besteld, binnen, uit voorraad), handmatig toevoegen, prijzen bevriezen, tekort naar de orderbatch.
- Stap 2: vullen uit een Inventor-export of een .sep van SEE Electrical (`Materiaallijst_Import_MariaDB.sql`): eerst een
  concept met het verschil, regels zonder artikel koppelen of negeren, pas na goedkeuren verandert de lijst; een import
  intrekken kan.
- Stap 3: reserveren uit vrije voorraad (`Materiaallijst_Reservering_MariaDB.sql`); Artikelvoorraad toont de reserveringen
  en waarschuwt bij uitboeken van meer dan er vrij is.
- Stap 4: samen bestellen over werkorders: het tekort gaat als één regel de orderbatch in, op de werkorder met het grootste
  tekort; `MateriaalDekking` (`Materiaallijst_Dekking_MariaDB.sql`) legt vast welk deel voor de andere werkorders is.
- Stap 5: kostenoverzicht (begroot, besteld, verwacht, verschil) per artikel en per werkorder; geen nieuwe tabel.
- Zonder een script staan de bijbehorende knoppen uit. Getest in geheugenmodus; SEE, echt uitboeken en het schrijven naar
  de echte tabellen zijn niet getest.

## Klein, 4 en 5-12-2026

- **Projecten** onthoudt in de browser welk project het laatst open stond (een link naar een project gaat voor).
- **Facturen** (uitgaand en inkomend): het zijpaneel loopt mee bij het scrollen (verzoek Edwin).
- **Tools ▸ Labels ▸ PCB-serienummers**: een .lblx voor NiceLabel (15 x 8 mm, drie op een rij). **Tools ▸ Configurator**:
  Kabelconfigurator en Omron Servo Configurator (1S-servoselector; tabel en regels in `Services/OmronServo.cs`).
- **Planning**: een nieuwe export uit Tom's Planner overzetten met behoud van kleur, koppeling en werknemers
  (`Planbord.NeemOver`); de knop is er voor de Directie, ook bij een gevulde planning.
