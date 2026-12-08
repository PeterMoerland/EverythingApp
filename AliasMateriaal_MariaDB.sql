-- ===========================================================================
--  Een alias mag bij een materiaal horen (wens Peter 8-12-2026).
--
--  Aanleiding: bouten uit Inventor heten bijvoorbeeld "DIN 912 - M4x16", in staal en in RVS. De koppeling naar een
--  artikel ging alleen op die naam, waardoor de stalen bout op het RVS-artikel uitkwam.
--
--    Materiaal   leeg (NULL) = de alias geldt voor elk materiaal, zoals alle aliassen tot nu toe
--                gevuld      = de alias geldt alleen voor een onderdeel met precies dit materiaal uit Inventor
--                              (kolom Material van de export, bijvoorbeeld "Staal" of "RVS")
--
--  Opzoeken: eerst de alias met dezelfde naam en hetzelfde materiaal, anders de alias zonder materiaal.
--  Gebruikt door de EverythingApp (Artikelen > Inventor-boom) en de Inventor-add-in (Collect Parts, Stuklijst).
--
--  Zonder deze kolom werkt alles zoals voorheen; alleen koppelen per materiaal kan dan niet.
--  Eenmalig uitvoeren op de MDE-database. Meerdere keren draaien kan geen kwaad.
--
--  Terugdraaien (aliassen met een materiaal eerst weghalen, anders gelden ze daarna voor elk materiaal):
--    DELETE FROM `MDEalias` WHERE COALESCE(`Materiaal`, '') <> '';
--    ALTER TABLE `MDEalias` DROP COLUMN `Materiaal`;
-- ===========================================================================

ALTER TABLE `MDEalias`
    ADD COLUMN IF NOT EXISTS `Materiaal` VARCHAR(100) NULL DEFAULT NULL AFTER `Alias`;
