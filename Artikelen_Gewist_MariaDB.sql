-- Artikelen: de vlag "gewist" (11-12-2026, wens Peter).
-- Een gewist artikel blijft in de database staan, met zijn bestellingen, voorraad, samenstellingen en de rest, maar komt
-- in de MDE-app niet meer voor bij het zoeken en kiezen van artikelen. Directie zet de vlag met de knop Wissen... in
-- Artikelen en haalt hem weer weg met Terugzetten. De artikelcode van een gewist artikel blijft bezet.
-- Zonder dit script werkt de app zoals voorheen; de knop Wissen... zegt dan dat het script nog gedraaid moet worden.
-- Voegt alleen toe en mag vaker draaien.

ALTER TABLE `Artikelen`
    ADD COLUMN IF NOT EXISTS `Gewist` DATETIME NULL DEFAULT NULL COMMENT 'Wanneer het artikel gewist is; NULL = niet gewist',
    ADD COLUMN IF NOT EXISTS `GewistDoor` INT NULL DEFAULT NULL COMMENT 'Werknemer-id van wie het artikel wiste';

-- Terugdraaien (de vlaggen zijn dan weg, de artikelen niet):
-- ALTER TABLE `Artikelen` DROP COLUMN `GewistDoor`, DROP COLUMN `Gewist`;
