-- Testrecept "Nulpositie instellen" voor de M-Pede-WJ1 (Swivel), punt van Peter Verschuure (2-12-2026).
-- Legt de 180-gradenpositie van beide FeeTech-motoren en de nulpositie vast: een keer 0x4000 (16384) naar het
-- ControlWord, daarna 0. De swivel moet daarbij recht uitgelijnd zijn.
--
-- Het recept heeft de instelling "kort": Test PCB toont het in een klein venster met een Start-knop
-- (nodig: de app van 2-12-2026 of later; een oudere app weigert de onbekende bouwsteen "kort").
--
-- Daarna (2-12-2026 later, wens Peter) een controle: de posities van Joint 1 en 2 (0x6010:1 en :2) lopen live mee met
-- een meter, tot Stop. Stop telt dan als klaar (nodig: agent 1.28.0; een oudere agent meldt het recept na Stop als
-- mislukt). Een bestaand recept bijwerken: DriveRecepten_SwivelNulpositie2_MariaDB.sql.
--
-- AANNAME: het ControlWord is object 0x7000 sub 0, type UINT (de afspraak voor MDE-slaves). Staat het in het ESI
-- van de Swivel op een andere index, sub of type, pas het recept dan aan bij Productie > Controllertypen >
-- Testrecepten. Hetzelfde geldt voor de wachttijd (0,5 s) tussen de twee schrijfacties.
--
-- Mag vaker draaien: bestaat het recept al bij dit type, dan gebeurt er niets.

INSERT INTO `DriveRecepten` (`DriveTypeID`, `Volgorde`, `Naam`, `Omschrijving`, `Stappen`, `Verplicht`, `AddedAt`)
SELECT t.`DriveTypeID`,
       (SELECT COALESCE(MAX(r2.`Volgorde`), 0) + 1 FROM `DriveRecepten` r2 WHERE r2.`DriveTypeID` = t.`DriveTypeID`),
       'Nulpositie instellen',
       'Lijn de swivel eerst recht uit. Start legt dan de nulpositie en de 180-gradenpositie van beide FeeTech-motoren vast. Daarna zie je de posities ter controle; druk op Stop als het klopt.',
       '[{"stap":"kort"},
 {"stap":"schrijf","naam":"Posities vastleggen (ControlWord 0x4000)","index":"0x7000","sub":0,"type":"UINT","waarde":16384},
 {"stap":"wacht","seconden":0.5},
 {"stap":"schrijf","naam":"ControlWord terug naar 0","index":"0x7000","sub":0,"type":"UINT","waarde":0,"stoppen":false},
 {"stap":"monitor","objecten":[{"index":"0x6010","sub":1,"type":"INT","naam":"Joint 1","min":-512,"max":512},
                               {"index":"0x6010","sub":2,"type":"INT","naam":"Joint 2","min":-512,"max":512}]},
 {"stap":"wacht","naam":"Controle: beweeg de swivel en kijk of de posities kloppen (Stop = klaar)","seconden":1800,"tot_stop":true}]',
       1, NOW()
  FROM `DriveTypen` t
 WHERE t.`ProductCode` = '0x0000DA93'
   AND NOT EXISTS (SELECT 1 FROM `DriveRecepten` r WHERE r.`DriveTypeID` = t.`DriveTypeID` AND r.`Naam` = 'Nulpositie instellen');

-- Terugdraaien:
-- DELETE r FROM `DriveRecepten` r JOIN `DriveTypen` t ON t.`DriveTypeID` = r.`DriveTypeID`
--  WHERE t.`ProductCode` = '0x0000DA93' AND r.`Naam` = 'Nulpositie instellen';
