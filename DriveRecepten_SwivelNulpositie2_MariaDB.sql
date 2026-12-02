-- Recept "Nulpositie instellen" van de M-Pede-WJ1 (Swivel): na het instellen de posities ter controle in beeld
-- (wens Peter, 2-12-2026). Werkt het bestaande recept bij; DriveRecepten_SwivelNulpositie_MariaDB.sql maakt het
-- voor een nieuwe database meteen zo aan.
--
-- Na de twee schrijfacties lopen Joint 1 en Joint 2 (0x6010:1 en :2, INT) live mee, elk met een meter van -512 tot 512,
-- tot de gebruiker op Stop drukt (hooguit 30 minuten). Stop telt dan als klaar: het recept is geslaagd.
--
-- Nodig: de app van 2-12-2026 (de meter) en werkplek-agent 1.28.0 ("tot_stop"). Met een oudere agent werkt het
-- meekijken ook, maar meldt het recept na Stop "MISLUKT: gestopt door de gebruiker".
--
-- AANNAME: de posities staan in 0x6010 sub 1 en 2 als INT met bereik -512..512 (zoals in het recept Identiteit), en
-- lezen na het instellen 0 als de swivel recht staat. Klopt dat niet met het ESI, pas het recept dan aan bij
-- Productie > Controllertypen > Testrecepten.
--
-- Mag vaker draaien: een recept dat de controle al heeft (of dat met de hand is aangepast met "tot_stop") blijft zoals het is.

UPDATE `DriveRecepten` r
  JOIN `DriveTypen` t ON t.`DriveTypeID` = r.`DriveTypeID`
   SET r.`Omschrijving` = 'Lijn de swivel eerst recht uit. Start legt dan de nulpositie en de 180-gradenpositie van beide FeeTech-motoren vast. Daarna zie je de posities ter controle; druk op Stop als het klopt.',
       r.`Stappen` = '[{"stap":"kort"},
 {"stap":"schrijf","naam":"Posities vastleggen (ControlWord 0x4000)","index":"0x7000","sub":0,"type":"UINT","waarde":16384},
 {"stap":"wacht","seconden":0.5},
 {"stap":"schrijf","naam":"ControlWord terug naar 0","index":"0x7000","sub":0,"type":"UINT","waarde":0,"stoppen":false},
 {"stap":"monitor","objecten":[{"index":"0x6010","sub":1,"type":"INT","naam":"Joint 1","min":-512,"max":512},
                               {"index":"0x6010","sub":2,"type":"INT","naam":"Joint 2","min":-512,"max":512}]},
 {"stap":"wacht","naam":"Controle: beweeg de swivel en kijk of de posities kloppen (Stop = klaar)","seconden":1800,"tot_stop":true}]'
 WHERE t.`ProductCode` = '0x0000DA93'
   AND r.`Naam` = 'Nulpositie instellen'
   AND r.`Stappen` NOT LIKE '%tot_stop%';

-- Terugdraaien (het recept van voor deze wijziging):
-- UPDATE `DriveRecepten` r JOIN `DriveTypen` t ON t.`DriveTypeID` = r.`DriveTypeID`
--    SET r.`Stappen` = '[{"stap":"kort"},
--  {"stap":"schrijf","naam":"Posities vastleggen (ControlWord 0x4000)","index":"0x7000","sub":0,"type":"UINT","waarde":16384},
--  {"stap":"wacht","seconden":0.5},
--  {"stap":"schrijf","naam":"ControlWord terug naar 0","index":"0x7000","sub":0,"type":"UINT","waarde":0,"stoppen":false}]'
--  WHERE t.`ProductCode` = '0x0000DA93' AND r.`Naam` = 'Nulpositie instellen';
