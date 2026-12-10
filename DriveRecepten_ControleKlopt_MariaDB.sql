-- Testrecepten met een controle ("tot_stop"): de tekst aanpassen aan de knop Klopt (punt Tim, 10-12-2026).
-- De app van 10-12-2026 rondt zo'n controle af met "✓ Klopt, afronden"; Stop betekent dan: niet bevestigd.
-- Dit script haalt " (Stop = klaar)" uit de stapnamen en past de omschrijving aan. De werking verandert er niet door:
-- de app laat " (Stop = klaar)" bij het tonen al weg. Geldt voor alle recepten (ook kopieën, bv. M-Pede-WJ2).
-- Mag vaker draaien.

UPDATE `DriveRecepten`
   SET `Stappen` = REPLACE(`Stappen`, ' (Stop = klaar)', '')
 WHERE `Stappen` LIKE '% (Stop = klaar)%';

UPDATE `DriveRecepten`
   SET `Omschrijving` = REPLACE(`Omschrijving`, 'druk op Stop als het klopt', 'druk op Klopt als het goed is')
 WHERE `Omschrijving` LIKE '%druk op Stop als het klopt%';

-- Nakijken:
-- SELECT r.`DriveReceptID`, t.`Naam`, r.`Naam`, r.`Omschrijving` FROM `DriveRecepten` r
--   JOIN `DriveTypen` t ON t.`DriveTypeID` = r.`DriveTypeID` WHERE r.`Stappen` LIKE '%tot_stop%';
