-- Toeslag inkoop -> verkoop in twee delen: overhead en marge (verzoek Peter, 9-12-2026).
-- Ze worden gestapeld: verkoop = inkoop x (1 + overhead/100) x (1 + marge/100).
-- Met overhead 22 % en marge 30 % is dat 1,22 x 1,30 = 1,586, dus een toeslag van 58,6 % (was 43 %).
-- De app zet de uitkomst ook in ToeslagInkoopVerkoop, zodat Access en alles wat die kolom leest hetzelfde rekent.
--
-- Let op: na dit script rekenen NIEUWE verkoopprijzen met 58,6 %. Bestaande verkoopprijzen veranderen niet vanzelf
-- (wel met de knop Kostprijs en verkoopprijs bijwerken bij een artikel, en bij Beheer > Prijzen bijwerken voor de
-- artikelen waarvan de kostprijs verandert).
--
-- Zelf draaien op de database van de app. Meerdere keren draaien kan geen kwaad. Zonder dit script werkt de
-- app zoals voorheen met alleen ToeslagInkoopVerkoop.

ALTER TABLE `General_settings`
    ADD COLUMN IF NOT EXISTS `OverheadPercentage` DECIMAL(10,3) NULL AFTER `ToeslagInkoopVerkoop`,
    ADD COLUMN IF NOT EXISTS `MargePercentage` DECIMAL(10,3) NULL AFTER `OverheadPercentage`;

UPDATE `General_settings`
   SET `OverheadPercentage` = 22,
       `MargePercentage` = 30,
       `ToeslagInkoopVerkoop` = ROUND(((1 + 22 / 100) * (1 + 30 / 100) - 1) * 100, 3);

-- Terugdraaien (de oude toeslag was 43):
-- UPDATE `General_settings` SET `ToeslagInkoopVerkoop` = 43;
-- ALTER TABLE `General_settings` DROP COLUMN `MargePercentage`, DROP COLUMN `OverheadPercentage`;
