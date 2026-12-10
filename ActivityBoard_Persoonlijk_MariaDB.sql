-- Activity board: persoonlijke boards (wens Peter, 10-12-2026).
-- Een vrij board kan "alleen voor mij" zijn: alleen de werknemer in PersoonlijkVan ziet het board en zijn activiteiten,
-- ook Directie niet. NULL = voor iedereen (alle bestaande boards blijven dus zoals ze zijn).
-- De regels (wie wat ziet, alleen jezelf toewijzen, geen koppelingen naar andere boards) staan in de app:
-- Services/ActToegang.cs. Wie rechtstreeks in de database kan, kan alles lezen.
-- Zonder dit script werkt het Activity board zoals het was; de keuze "alleen voor mij" staat er dan niet.
-- Mag vaker draaien.

ALTER TABLE `ActivityBoards`
  ADD COLUMN IF NOT EXISTS `PersoonlijkVan` INT NULL COMMENT 'Werknemer-id: alleen deze werknemer ziet het board; NULL = iedereen',
  ADD INDEX IF NOT EXISTS `IX_ActivityBoards_PersoonlijkVan` (`PersoonlijkVan`);

-- Nakijken:
-- SELECT `BoardID`, `Naam`, `PersoonlijkVan` FROM `ActivityBoards` WHERE `PersoonlijkVan` IS NOT NULL;
-- Terugdraaien (persoonlijke boards worden dan voor iedereen zichtbaar):
-- ALTER TABLE `ActivityBoards` DROP INDEX `IX_ActivityBoards_PersoonlijkVan`, DROP COLUMN `PersoonlijkVan`;
