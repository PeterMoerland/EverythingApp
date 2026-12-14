-- Planning: halve dagen van balken afronden naar hele dagen (puntje Freek 14-12-2026).
-- Een balk die 's middags begint (12:30) begint daarna om 8:00 dezelfde dag; een balk die 's middags eindigt (12:30)
-- eindigt daarna om 17:00 dezelfde dag. Balken worden dus hooguit een halve dag langer aan elke kant, nooit korter.
-- Symbolen (mijlpaal, levering) blijven zoals ze zijn. Mag vaker draaien.

-- Eerst kijken wat er verandert (wijzigt niets):
SELECT COUNT(*) AS balken,
       SUM(TIME(`Start`) BETWEEN '10:00:00' AND '14:59:59') AS begint_middag,
       SUM(TIME(`Einde`) BETWEEN '10:00:00' AND '14:59:59') AS eindigt_middag
  FROM `PlanbordItems` WHERE `Symbool` = 0;

-- Reservekopie van wat er verandert (om terug te kunnen):
CREATE TABLE IF NOT EXISTS `PlanbordItems_HalveDagen_20261214` AS
SELECT `ItemID`, `Start`, `Einde` FROM `PlanbordItems`
 WHERE `Symbool` = 0 AND (TIME(`Start`) BETWEEN '10:00:00' AND '14:59:59' OR TIME(`Einde`) BETWEEN '10:00:00' AND '14:59:59');

UPDATE `PlanbordItems` SET `Start` = TIMESTAMP(DATE(`Start`), '08:00:00')
 WHERE `Symbool` = 0 AND TIME(`Start`) BETWEEN '10:00:00' AND '14:59:59';
UPDATE `PlanbordItems` SET `Einde` = TIMESTAMP(DATE(`Einde`), '17:00:00')
 WHERE `Symbool` = 0 AND TIME(`Einde`) BETWEEN '10:00:00' AND '14:59:59';

-- Terugdraaien:
-- UPDATE `PlanbordItems` i JOIN `PlanbordItems_HalveDagen_20261214` k ON k.`ItemID` = i.`ItemID` SET i.`Start` = k.`Start`, i.`Einde` = k.`Einde`;
-- DROP TABLE `PlanbordItems_HalveDagen_20261214`;
