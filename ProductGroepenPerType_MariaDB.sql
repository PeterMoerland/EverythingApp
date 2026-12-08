-- Groepen per producttype (wens Peter, 8-12-2026)
--
-- Een groep (ProductGroepen) hoort voortaan bij een producttype uit ProductTypes: Half-fabricaat heeft PCBA, Motor en
-- Kabel; bij Product en Machine komen eigen groepen (Robot, Swivel, Andela …), te beheren in Producten ▸ ✎ Groepen.
-- Dit script voegt alleen een kolom toe en hangt de bestaande groepen aan Half-fabricaat; het mag vaker gedraaid worden.
-- Zolang het niet gedraaid is werkt alles als voorheen, maar zijn groepen in de app niet te wijzigen.

ALTER TABLE `ProductGroepen`
    ADD COLUMN IF NOT EXISTS `ProductTypeID` INT NULL COMMENT 'ProductTypes.ProductTypeID waar de groep bij hoort; leeg = bij elk type te kiezen' AFTER `Naam`;

-- De groepen van nu zijn allemaal van halffabricaten.
UPDATE `ProductGroepen`
   SET `ProductTypeID` = (SELECT `ProductTypeID` FROM `ProductTypes` WHERE `Afkorting` = 'HALF' LIMIT 1)
 WHERE `ProductTypeID` IS NULL;

-- Dezelfde naam mag bij een ander producttype nog een keer voorkomen.
ALTER TABLE `ProductGroepen` DROP INDEX IF EXISTS `uq_groep_naam`;
ALTER TABLE `ProductGroepen` ADD UNIQUE INDEX IF NOT EXISTS `uq_groep_type_naam` (`ProductTypeID`, `Naam`);
ALTER TABLE `ProductGroepen` ADD INDEX IF NOT EXISTS `ix_groep_type` (`ProductTypeID`);

-- Terugdraaien (alleen zolang geen naam twee keer voorkomt):
-- ALTER TABLE `ProductGroepen` DROP INDEX `uq_groep_type_naam`, DROP INDEX `ix_groep_type`, DROP COLUMN `ProductTypeID`,
--     ADD UNIQUE INDEX `uq_groep_naam` (`Naam`);
