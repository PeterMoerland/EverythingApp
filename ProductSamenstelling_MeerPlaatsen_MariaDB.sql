-- Hetzelfde product meer keren in de stuklijst van een producttype (wens gebruiker 2-12-2026):
-- bv. vijf robots van hetzelfde type in een machine, elk op een eigen regel (plaats).
--
-- 1. De unieke sleutel (een product maar een keer per stuklijst) vervalt.
-- 2. Nieuwe zijtabel: op welke regel (plaats) een gekoppeld exemplaar staat. De koppeling zelf
--    blijft Producten.ParentProductenID; zonder regel hier vult een exemplaar de eerste vrije
--    regel van zijn soort.
--
-- Voegt alleen toe / haalt alleen de sleutel weg; mag vaker draaien (MariaDB 10.11).
-- Zonder dit script werkt alles zoals voorheen; een product een tweede keer toevoegen geeft dan
-- de melding dat dit script eerst gedraaid moet worden.

ALTER TABLE `ProductSamenstelling`
    ADD INDEX IF NOT EXISTS `ix_samenstelling_product` (`ProductNameID`, `Volgorde`);

ALTER TABLE `ProductSamenstelling`
    DROP INDEX IF EXISTS `uq_samenstelling`;

CREATE TABLE IF NOT EXISTS `ProductSamenstellingPlaats` (
    `ProductenID`      INT NOT NULL COMMENT 'het gekoppelde exemplaar (Producten)',
    `SamenstellingID`  INT NOT NULL COMMENT 'de regel van de stuklijst waar het staat (ProductSamenstelling)',
    PRIMARY KEY (`ProductenID`),
    KEY `ix_plaats_regel` (`SamenstellingID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Terugdraaien (kan alleen als geen product meer dubbel in een stuklijst staat):
-- DROP TABLE `ProductSamenstellingPlaats`;
-- ALTER TABLE `ProductSamenstelling` ADD UNIQUE KEY `uq_samenstelling` (`ProductNameID`, `OnderdeelNameID`);
