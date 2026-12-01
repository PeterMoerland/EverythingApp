
-- ===========================================================================
--  Onderdelen uit een Inventor-export negeren, "dummy" (wens gebruiker 1-12-2026).
--  Artikelen > Inventor-boom: een rode regel zonder artikel kan genegeerd worden. Hij is dan niet meer rood, krijgt een
--  ovaal met "dummy" en komt niet in de artikelsamenstelling. Herstellen = de regel uit deze tabel wissen (klik op het
--  ovaal).
--
--  De sleutel is het bestand uit Inventor, niet de regel van een export, zodat het ook voor volgende exports geldt:
--
--    OuderReferentie   InventorReference van de samenstelling erboven (GUID + bestandsnaam); leeg = overal, in elke
--                      samenstelling waar het onderdeel in zit
--    Referentie        InventorReference van het onderdeel zelf; leeg = op naam, voor een regel zonder bestand
--                      (virtuele component, of een export van voor 30-11-2026)
--    Partnummer        de naam uit Inventor: ter informatie, en de sleutel als Referentie leeg is
--    Reden             optioneel
--    Door, Op          wie (Werknemer-id) en wanneer
--
--  Bewust GUID + bestandsnaam en niet de GUID alleen: een kopie van een part houdt in Inventor de GUID van het
--  origineel. Een genegeerde samenstelling neemt in de app alles eronder mee.
--
--  Zonder deze tabel werkt de Inventor-boom gewoon; alleen negeren kan dan niet.
--  Eenmalig uitvoeren op de MDE-database. Meerdere keren draaien kan geen kwaad.
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `InventorNegeer` (
    `InventorNegeerID` INT NOT NULL AUTO_INCREMENT,
    `OuderReferentie`  VARCHAR(200) NOT NULL DEFAULT '',
    `Referentie`       VARCHAR(200) NOT NULL DEFAULT '',
    `Partnummer`       VARCHAR(100) NOT NULL DEFAULT '',
    `Reden`            VARCHAR(250) NULL,
    `Door`             INT NULL,
    `Op`               DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`InventorNegeerID`),
    KEY `idx_InventorNegeer_Referentie` (`Referentie`),
    KEY `idx_InventorNegeer_Partnummer` (`Partnummer`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci;

-- Controle achteraf:
-- SELECT * FROM `InventorNegeer` ORDER BY `InventorNegeerID` DESC;

-- Terugdraaien (alle dummy's zijn dan weer gewone regels):
-- DROP TABLE `InventorNegeer`;
