-- ===========================================================================
--  Verbeterverzoeken: bij welke app hoort het verzoek (wens Peter 23-12-2026).
--  Kolom App, vrije tekst tot 40 tekens. De namen die de pagina kent:
--      'Everything App'    de MDE-app (het lampje en de pagina Verbeterverzoeken vullen dit in)
--      'Inventor Add-in'   de knop Idee in de Inventor add-in
--      'Fusion Add-in'     de Fusion add-in
--  Een andere naam mag ook; die komt vanzelf in het filter.
--
--  Bestaande verzoeken: wat uit Inventor kwam (Pagina begint met 'Inventor ') wordt 'Inventor Add-in', de rest
--  'Everything App'. Een verzoek zonder App (een add-in die de kolom nog niet vult) toont de pagina op dezelfde manier.
--
--  Eenmalig uitvoeren op de MDE-database. Veilig om nog eens te draaien. Zonder dit script werkt de pagina gewoon:
--  het filter is er, maar de app van een verzoek is dan niet te wijzigen.
-- ===========================================================================

ALTER TABLE `Verbeterverzoeken` ADD COLUMN IF NOT EXISTS `App` VARCHAR(40) NULL;

UPDATE `Verbeterverzoeken` SET `App` = 'Inventor Add-in' WHERE `App` IS NULL AND `Pagina` LIKE 'Inventor %';
UPDATE `Verbeterverzoeken` SET `App` = 'Everything App'  WHERE `App` IS NULL;
