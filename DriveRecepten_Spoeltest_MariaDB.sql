-- Testrecept "Spoeltest" (wens Peter, 10-12-2026): in een bak met water hangen, 2 minuten vacuüm zuigen,
-- uit het water halen, 5 minuten blazen.
--
-- Komt bij elk controllertype dat het recept "Vacuüm en blaas" al heeft (dus kleppen op 0x7020: sub 1 = vacuüm,
-- sub 2 = blazen). Niet verplicht. Perslucht nodig. Aanpassen kan bij Productie > Controllertypen > Testrecepten.
--
-- De twee instructies zijn een stap "melding": een venster met de tekst, het recept wacht tot je op OK drukt.
-- Bij "uit het water halen" en aan het eind klinkt een signaal. Vraagt werkplek-agent 1.29.0 en de app van
-- 10-12-2026; een oudere agent meldt "onbekende bouwsteen 'melding'".
-- De uit-stappen hebben "stoppen": false; bij Stop zet de agent de uitgangen ook zelf uit.
--
-- Mag vaker draaien: een type dat het recept al heeft, wordt overgeslagen.

INSERT INTO `DriveRecepten` (`DriveTypeID`, `Volgorde`, `Naam`, `Omschrijving`, `Stappen`, `Verplicht`, `AddedAt`)
SELECT DISTINCT v.`DriveTypeID`, 10, 'Spoeltest',
       'Spoelen met water: 2 minuten vacuüm zuigen in een bak met water, daarna 5 minuten droogblazen (perslucht nodig).',
       '[{"stap":"monitor","objecten":[{"index":"0x6020","sub":0,"type":"UINT","naam":"Druk (bar x100)"}]},
 {"stap":"melding","naam":"In het water hangen","tekst":"Hang het product in de bak met water en druk daarna op OK."},
 {"stap":"schrijf","naam":"Vacuüm aan","index":"0x7020","sub":1,"type":"BOOL","waarde":1},
 {"stap":"wacht","naam":"2 minuten vacuüm zuigen","seconden":120},
 {"stap":"schrijf","naam":"Vacuüm uit","index":"0x7020","sub":1,"type":"BOOL","waarde":0,"stoppen":false},
 {"stap":"melding","naam":"Uit het water halen","tekst":"Haal het product uit het water en druk daarna op OK. Dan wordt er 5 minuten geblazen.","geluid":true},
 {"stap":"schrijf","naam":"Blazen aan","index":"0x7020","sub":2,"type":"BOOL","waarde":1},
 {"stap":"wacht","naam":"5 minuten blazen","seconden":300},
 {"stap":"schrijf","naam":"Blazen uit","index":"0x7020","sub":2,"type":"BOOL","waarde":0,"stoppen":false},
 {"stap":"melding","naam":"Klaar","tekst":"De spoeltest is klaar.","geluid":true,"stoppen":false}]', 0, NOW()
  FROM `DriveRecepten` v
 WHERE v.`Naam` = 'Vacuüm en blaas'
   AND NOT EXISTS (SELECT 1 FROM `DriveRecepten` r WHERE r.`DriveTypeID` = v.`DriveTypeID` AND r.`Naam` = 'Spoeltest');

-- Nakijken:
-- SELECT t.`Naam`, r.`Naam`, r.`Volgorde` FROM `DriveRecepten` r JOIN `DriveTypen` t ON t.`DriveTypeID` = r.`DriveTypeID` WHERE r.`Naam` = 'Spoeltest';
-- Terugdraaien:
-- DELETE FROM `DriveRecepten` WHERE `Naam` = 'Spoeltest';
