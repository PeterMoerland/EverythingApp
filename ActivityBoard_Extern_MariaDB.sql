-- ===========================================================================
--  Activity board (verzoek Leon, 14-12-2026): een activiteit ook aan iemand buiten MDE kunnen toewijzen, bijvoorbeeld
--  de klant die het punt oppakt. Vrije tekst (de naam van de klant, een leverancier of een contactpersoon);
--  NULL = niet extern toegewezen.
--
--  Na ActivityBoard_MariaDB.sql uitvoeren. Veilig om nog eens te draaien. Zonder dit script werkt het board gewoon
--  door; bij "Extern" staat dan dat dit script nog uitgevoerd moet worden.
--
--  Terugdraaien: ALTER TABLE `ActivityBoardActiviteiten` DROP COLUMN `Extern`;
-- ===========================================================================

ALTER TABLE `ActivityBoardActiviteiten` ADD COLUMN IF NOT EXISTS `Extern` VARCHAR(100) NULL AFTER `Vervaldatum`;
