-- Orders bij externe platforms (JLC3DP, later andere printbedrijven) koppelen aan PO's (verzoek Peter, 9-12-2026).
--
-- ExterneOrderKoppeling: de koppelingen die met de hand gelegd of bevestigd zijn. Wat de app zelf zeker weet, wordt
--   niet bewaard maar elke keer opnieuw bepaald: het nummer van het platform (bij JLC het W-nummer) staat in de
--   opmerking van de PO, of alle artikelnummers van de bestelling staan in één PO. Eén PO kan bij meerdere
--   platformbestellingen horen en andersom.
--   Bron         = het platform ('JLC3DP'; later bijv. 'JLCPCB', 'JLCCNC', 'Craftcloud').
--   ExternNummer = het nummer van de bestelling bij dat platform.
--   Hoe          = 'hand' (PO-nummer ingetypt) of 'voorstel' (voorstel van de app bevestigd).
--
-- ExternPlatformRelatie: bij welke relaties (leveranciers) de PO's van een platform staan; daar zoekt de app naar
--   passende PO's. JLC3DP-bestellingen staan onder JLCPCB en JLCCNC. Zonder regels voor een platform neemt de app
--   de relaties waarvan de naam met JLC begint.
--
-- Zelf draaien op de database van de app. Meerdere keren draaien kan geen kwaad. Zonder dit script werkt het
-- automatisch koppelen gewoon; alleen met de hand koppelen kan dan niet.

CREATE TABLE IF NOT EXISTS `ExterneOrderKoppeling` (
    `KoppelingID`   INT NOT NULL AUTO_INCREMENT,
    `Bron`          VARCHAR(20) NOT NULL,
    `ExternNummer`  VARCHAR(50) NOT NULL,
    `OrderID`       INT NOT NULL,
    `Hoe`           VARCHAR(20) NOT NULL DEFAULT 'hand',
    `Door`          INT NULL,
    `Op`            DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`KoppelingID`),
    UNIQUE KEY `UX_ExterneOrderKoppeling` (`Bron`, `ExternNummer`, `OrderID`),
    KEY `IX_ExterneOrderKoppeling_Order` (`OrderID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `ExternPlatformRelatie` (
    `Bron`       VARCHAR(20) NOT NULL,
    `RelatieID`  INT NOT NULL,
    PRIMARY KEY (`Bron`, `RelatieID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT IGNORE INTO `ExternPlatformRelatie` (`Bron`, `RelatieID`)
SELECT 'JLC3DP', `id_supplier` FROM `Relations` WHERE `name` IN ('JLCPCB', 'JLCCNC');
