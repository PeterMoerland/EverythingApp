-- ===========================================================================
--  Content Center-onderdelen aan en uit in de samenstellingsoverzichten en de materiaallijst (wens Peter 24-12-2026).
--  De Inventor-add-in geeft per regel van een export mee of het een Content Center-onderdeel is
--  (InventorAssemblyTree.isContentCenter). Bij Artikeldatabase bijwerken (Artikelen > Inventor-boom) neemt de app dat
--  over in de artikelsamenstelling:
--
--    ContentCenter   1 = Content Center-onderdeel, 0 = niet, leeg = onbekend (handmatige regel, of een import
--                    van voor deze kolom of uit een export zonder deze aanduiding)
--
--  Zonder deze kolom werkt alles zoals voorheen; de schakelaar Content Center doet dan niets.
--  Bestaande regels krijgen hun waarde pas als er een nieuwe export uit Inventor geimporteerd wordt.
--
--  Eenmalig uitvoeren op de MDE-database. Meerdere keren draaien kan geen kwaad.
-- ===========================================================================

ALTER TABLE `ArtikelSamenstelling`
    ADD COLUMN IF NOT EXISTS `ContentCenter` TINYINT(1) NULL;

-- Controle achteraf:
-- SELECT `ContentCenter`, COUNT(*) FROM `ArtikelSamenstelling` GROUP BY `ContentCenter`;

-- Terugdraaien:
-- ALTER TABLE `ArtikelSamenstelling` DROP COLUMN `ContentCenter`;
