
-- ===========================================================================
--  Artikelsamenstellingen bijwerken uit een export van Inventor (wens gebruiker 30-11-2026).
--  Artikelen > Inventor-boom > Artikeldatabase bijwerken zet de directe onderdelen van elke samenstelling in de boom
--  in ArtikelSamenstelling. Per regel moet te zien zijn waar hij vandaan komt, zodat een volgende import de
--  veranderingen kan aanwijzen:
--
--    InventorImport            bestond al (uit Access): 1 = regel uit Inventor, leeg of 0 = handmatig
--    InventorAssemblyExportID  de export waarmee de regel voor het laatst is gezet of vergeleken
--    ImportOp, ImportDoor      wanneer en door wie (Werknemer-id)
--
--  Handmatige regels (kabels en dergelijke) houden deze kolommen leeg en worden door een import nooit aangeraakt.
--  Zonder deze kolommen weigert de app bij te werken.
--
--  Eenmalig uitvoeren op de MDE-database. Meerdere keren draaien kan geen kwaad.
-- ===========================================================================

ALTER TABLE `ArtikelSamenstelling`
    ADD COLUMN IF NOT EXISTS `InventorAssemblyExportID` INT NULL,
    ADD COLUMN IF NOT EXISTS `ImportOp` DATETIME NULL,
    ADD COLUMN IF NOT EXISTS `ImportDoor` INT NULL;

-- ---------------------------------------------------------------------------
--  Eenmalig: het vinkje Samenstelling aanzetten bij elk artikel dat al onderdelen heeft (30-11-2026: dat zijn er 2).
--  Zet alleen vinkjes aan, haalt er geen weg.
-- ---------------------------------------------------------------------------

UPDATE `Artikelen` a
   SET a.`Samenstelling` = 1
 WHERE COALESCE(a.`Samenstelling`, 0) = 0
   AND EXISTS (SELECT 1 FROM `ArtikelSamenstelling` s WHERE s.`ArtikelParentID` = a.`ArtikelID`);

-- Controle achteraf (moet 0 geven):
-- SELECT COUNT(DISTINCT s.`ArtikelParentID`) FROM `ArtikelSamenstelling` s JOIN `Artikelen` a ON a.`ArtikelID` = s.`ArtikelParentID` WHERE COALESCE(a.`Samenstelling`, 0) = 0;

-- Terugdraaien van de kolommen (de vinkjes blijven staan):
-- ALTER TABLE `ArtikelSamenstelling` DROP COLUMN `InventorAssemblyExportID`, DROP COLUMN `ImportOp`, DROP COLUMN `ImportDoor`;
