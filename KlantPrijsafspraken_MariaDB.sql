-- Prijsafspraken met klanten (verzoek Peter, 9-12-2026).
--
-- KlantMarges: de marge per klant per periode. De prijs voor een klant wordt
--   kostprijs x (1 + overhead) x (1 + klantmarge); zonder geldige klantmarge geldt de algemene marge
--   (General_settings.MargePercentage). Bewust een eigen tabel en niet een veld in Tariefafspraken: die worden in de
--   app niet beheerd, en een tariefafspraak met alleen een marge zou bij de uren-import als geldige afspraak tellen.
--
-- KlantPrijsafspraken: de materiaallijst met afgesproken prijzen per klant. Bij het vastleggen van de prijs wordt
--   ook de inkoopprijs (VastgesteldeKostprijs op dat moment) bewaard; is de kostprijs later hoger, dan toont de app
--   de afspraak als verouderd. BerekendBijAfspraak = wat de app op dat moment voorstelde (om te zien of er van
--   afgeweken is).
--
-- Zelf draaien op de database van de app. Meerdere keren draaien kan geen kwaad. Zonder dit script toont de app
-- bij een relatie en een artikel dat de tabellen nog ontbreken; de rest werkt gewoon.

CREATE TABLE IF NOT EXISTS `KlantMarges` (
    `KlantMargeID`    INT NOT NULL AUTO_INCREMENT,
    `RelatieID`       INT NOT NULL,
    `GeldigVan`       DATE NULL,
    `GeldigTot`       DATE NULL,
    `MargePercentage` DECIMAL(10,3) NOT NULL,
    `Opmerking`       VARCHAR(200) NOT NULL DEFAULT '',
    `AangemaaktDoor`  INT NULL,
    `AangemaaktOp`    DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `GewijzigdDoor`   INT NULL,
    `GewijzigdOp`     DATETIME NULL,
    PRIMARY KEY (`KlantMargeID`),
    KEY `IX_KlantMarges_Relatie` (`RelatieID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `KlantPrijsafspraken` (
    `PrijsafspraakID`     INT NOT NULL AUTO_INCREMENT,
    `RelatieID`           INT NOT NULL,
    `ArtikelID`           INT NOT NULL,
    `Prijs`               DECIMAL(12,4) NOT NULL,
    `InkoopBijAfspraak`   DECIMAL(12,4) NOT NULL DEFAULT 0,
    `BerekendBijAfspraak` DECIMAL(12,4) NULL,
    `GeldigVan`           DATE NULL,
    `GeldigTot`           DATE NULL,
    `Opmerking`           VARCHAR(200) NOT NULL DEFAULT '',
    `AangemaaktDoor`      INT NULL,
    `AangemaaktOp`        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `GewijzigdDoor`       INT NULL,
    `GewijzigdOp`         DATETIME NULL,
    PRIMARY KEY (`PrijsafspraakID`),
    KEY `IX_KlantPrijsafspraken_Relatie` (`RelatieID`),
    KEY `IX_KlantPrijsafspraken_Artikel` (`ArtikelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Terugdraaien:
-- DROP TABLE `KlantPrijsafspraken`;
-- DROP TABLE `KlantMarges`;
