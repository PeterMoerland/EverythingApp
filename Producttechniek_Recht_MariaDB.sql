-- ===========================================================================
--  Recht Producttechniek (wens Peter 23-12-2026): de tab Techniek van een producttype in Producten wijzigen
--  (technieken, stappen, drive-posities, parametersets). Tot nu toe alleen Directie; Directie mag het nog steeds.
--  Zetten in Werknemers ▸ Rechten ▸ Producttechniek. Mag vaker draaien.
-- ===========================================================================
ALTER TABLE `Werknemers` ADD COLUMN IF NOT EXISTS `Producttechniek` TINYINT(1) NOT NULL DEFAULT 0;

-- Wie het recht heeft:
-- SELECT `Werknemer-id`, `NaamVoluit` FROM `Werknemers` WHERE `Producttechniek` <> 0;
