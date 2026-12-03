-- De map waar de projecten van een klant staan (wens Peter 3-12-2026): Relaties > relatie > tab Opties, veld
-- Projectmap, alleen bij een relatie die klant is. Kiezen gaat met een bladervenster dat de mappen op de server
-- leest, onder de hoofdmap uit appsettings.json (Projectmappen:Hoofdmap). Bij een nieuw project (Projecten > Nieuw
-- project) maakt de app onder deze map de map van het project met de standaard mapstructuur; heeft de klant nog
-- geen map, dan vraagt hij erom en bewaart hij hem hier.
--
-- Voegt alleen toe; mag vaker gedraaid worden. Zonder deze kolom staat het veld er niet en werkt de rest zoals voorheen.
-- Terugdraaien: ALTER TABLE `Relations` DROP COLUMN `Projectmap`;

ALTER TABLE `Relations`
    ADD COLUMN IF NOT EXISTS `Projectmap` VARCHAR(255) NULL COMMENT 'map met de projecten van deze klant';
