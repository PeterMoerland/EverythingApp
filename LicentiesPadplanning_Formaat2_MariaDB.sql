-- Padplanning-licenties, formaat 2 (LICENSE-TOOL-SPEC.md 2.0, 8-12-2026)
--
-- Een licentie in formaat 2 hangt aan hardware-onderdelen van de pc (TPM, netwerkpoorten, schijf) in plaats van aan de
-- Machine ID. Dit script voegt alleen kolommen toe; het mag vaker gedraaid worden en verandert geen bestaande gegevens.
-- Zolang het niet gedraaid is werkt de app als voorheen, maar neemt hij geen aanvragen in en geeft hij geen licenties uit
-- (de melding noemt dit script).
--
-- Het derde onderdeel, de schijf, staat al in PpLicHardware.FysDiskHash.

ALTER TABLE `PpLicHardware`
    ADD COLUMN IF NOT EXISTS `TpmHash`          VARCHAR(64) NULL COMMENT 'Formaat 2: SHA-256 van de TPM (TpmEkHash), leeg = geen TPM',
    ADD COLUMN IF NOT EXISTS `OnboardMacHash`   VARCHAR(64) NULL COMMENT 'Formaat 2: alle vaste netwerkpoorten samen, een hash',
    ADD COLUMN IF NOT EXISTS `OnboardMacAantal` INT NULL         COMMENT 'Formaat 2: aantal vaste netwerkpoorten';

ALTER TABLE `PpLicLicenties`
    ADD COLUMN IF NOT EXISTS `Onderdelen` VARCHAR(20) NULL COMMENT 'Formaat 2: de onderdelen in de licentie, bv. Tpm,Mac,Disk; leeg = formaat 1',
    ADD COLUMN IF NOT EXISTS `Vereist`    INT NULL         COMMENT 'Formaat 2: hoeveel onderdelen moeten kloppen; leeg = formaat 1';

-- Terugdraaien (alleen zolang er nog geen licentie in formaat 2 is uitgegeven):
-- ALTER TABLE `PpLicHardware`  DROP COLUMN `TpmHash`, DROP COLUMN `OnboardMacHash`, DROP COLUMN `OnboardMacAantal`;
-- ALTER TABLE `PpLicLicenties` DROP COLUMN `Onderdelen`, DROP COLUMN `Vereist`;
