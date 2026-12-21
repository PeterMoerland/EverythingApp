-- ===========================================================================
--  Orders tussen MDE en MPR, stap 3: productieplanning (voorstel 21-12-2026, besluiten Peter):
--    - een productieorder per serie: bouw N exemplaren van een producttype, start- en klaardatum, voor orderregels of
--      voor de eigen voorraad; bij Starten maakt hij de exemplaren aan (Producten.ProductieorderID);
--    - halffabricaten worden mee gepland: via de stuklijst (ProductSamenstelling) eigen productieorders (OuderID);
--    - per producttype een gewenste voorraad en een doorlooptijd (werkdagen, plus extra per stuk);
--    - elke productieorder staat als rij met een balk op het planbord, groep "Productie MPR" (PlanbordRijID).
--  Voegt alleen toe.
--
--  Eenmalig uitvoeren op de MDE-database, NA VerkoopOrdersMpr_MariaDB.sql en PakbonLeveren_MariaDB.sql.
--  Veilig om nog eens te draaien.
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `Productieorders` (
    `ProductieorderID` INT NOT NULL AUTO_INCREMENT,
    `Nummer`           VARCHAR(20) NOT NULL,          -- PR-2027-001, per jaar opnieuw vanaf 001
    `ProductNameID`    INT NOT NULL,                  -- ProductNames: wat er gebouwd wordt
    `BvID`             INT NULL,                      -- de bouwende BV (MPR)
    `Aantal`           INT NOT NULL DEFAULT 1,
    `StartOp`          DATE NULL,
    `KlaarOp`          DATE NULL,                     -- uiterlijk klaar
    `Status`           VARCHAR(12) NOT NULL DEFAULT 'gepland',   -- gepland | gestart | klaar | vervallen
    `OuderID`          INT NULL,                      -- productieorder waarvoor dit halffabricaat gebouwd wordt
    `PlanbordRijID`    INT NULL,                      -- PlanbordRijen.RijID
    `Opmerking`        VARCHAR(500) NULL,
    `AangemaaktOp`     DATETIME NOT NULL,
    `AangemaaktDoor`   INT NULL,
    `GestartOp`        DATETIME NULL,
    `GestartDoor`      INT NULL,
    PRIMARY KEY (`ProductieorderID`),
    UNIQUE KEY `UX_Productieorders_Nummer` (`Nummer`),
    KEY `IX_Productieorders_Type` (`ProductNameID`, `Status`),
    KEY `IX_Productieorders_Ouder` (`OuderID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Welke verkooporderregels (en hoeveel) een productieorder dekt; geen regels = voor de voorraad.
CREATE TABLE IF NOT EXISTS `ProductieorderRegels` (
    `ProductieorderRegelID` INT NOT NULL AUTO_INCREMENT,
    `ProductieorderID`      INT NOT NULL,
    `VerkoopOrderRegelID`   INT NOT NULL,
    `Aantal`                INT NOT NULL DEFAULT 1,
    PRIMARY KEY (`ProductieorderRegelID`),
    KEY `IX_ProductieorderRegels_Regel` (`VerkoopOrderRegelID`),
    CONSTRAINT `FK_ProductieorderRegels_Order` FOREIGN KEY (`ProductieorderID`)
        REFERENCES `Productieorders` (`ProductieorderID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

ALTER TABLE `Producten`
    ADD COLUMN IF NOT EXISTS `ProductieorderID` INT NULL;

ALTER TABLE `Producten`
    ADD INDEX IF NOT EXISTS `IX_Producten_Productieorder` (`ProductieorderID`);

-- Per producttype: gewenste voorraad (leeg = niet op voorraad bouwen) en doorlooptijd.
ALTER TABLE `ProductNameExtra`
    ADD COLUMN IF NOT EXISTS `GewensteVoorraad`  INT NULL,
    ADD COLUMN IF NOT EXISTS `DoorlooptijdDagen` INT NULL,               -- werkdagen voor de eerste
    ADD COLUMN IF NOT EXISTS `DagenPerStuk`      DECIMAL(6,2) NULL;      -- extra werkdagen per volgend exemplaar
