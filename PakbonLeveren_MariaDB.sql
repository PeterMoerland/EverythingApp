-- ===========================================================================
--  Orders tussen MDE en MPR, stap 2: leveren (voorstel 21-12-2026, besluiten Peter):
--    - serienummers op de pakbon: per pakbonregel de geleverde exemplaren (verplicht bij een regel met een producttype);
--      een geleverd exemplaar krijgt de klant als eigenaar en de nieuwe status Geleverd (geldt voor elke klant);
--    - een pakbon boekt de regels "uit voorraad" uit bij de leverende BV (te weinig = waarschuwen en toch leveren);
--    - de afzender op de pakbon is de BV van de verkooporder;
--    - de verkoopfactuur aan een eigen BV wordt bij die BV vanzelf een inkoopfactuur, gekoppeld aan de PO.
--  Voegt alleen toe; bestaande pakbonnen, exemplaren en facturen werken ongewijzigd.
--
--  Eenmalig uitvoeren op de MDE-database, NA VerkoopOrdersMpr_MariaDB.sql. Veilig om nog eens te draaien.
-- ===========================================================================

-- Afzender van de pakbon (Relations.id_supplier van de eigen BV); NULL = de standaard (Pakbonnen:Afzender).
ALTER TABLE `Pakbonnen`
    ADD COLUMN IF NOT EXISTS `BvID` INT NULL;

-- Welke exemplaren met welke pakbonregel zijn geleverd, met hun stand van daarvoor (om terug te zetten bij wissen).
CREATE TABLE IF NOT EXISTS `PakbonItemProducten` (
    `PakbonItemProductID` INT NOT NULL AUTO_INCREMENT,
    `PakbonItemID`        INT NOT NULL,           -- PakbonItem.PakbonItemID
    `ProductenID`         INT NOT NULL,           -- Producten.ProductenID
    `VorigeKlantID`       INT NULL,
    `VorigeStatusID`      INT NULL,
    `Op`                  DATETIME NOT NULL,
    `Door`                INT NULL,
    PRIMARY KEY (`PakbonItemProductID`),
    UNIQUE KEY `UX_PakbonItemProducten` (`PakbonItemID`, `ProductenID`),
    KEY `IX_PakbonItemProducten_Product` (`ProductenID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- De voorraadmutatie die een pakbonregel uitboekte (om terug te boeken bij wissen).
CREATE TABLE IF NOT EXISTS `PakbonItemVoorraad` (
    `PakbonItemVoorraadID` INT NOT NULL AUTO_INCREMENT,
    `PakbonItemID`         INT NOT NULL,
    `VoorraadMutatiesID`   INT NOT NULL,
    `Op`                   DATETIME NOT NULL,
    `Door`                 INT NULL,
    PRIMARY KEY (`PakbonItemVoorraadID`),
    KEY `IX_PakbonItemVoorraad_Item` (`PakbonItemID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Nieuwe productstatus Geleverd (achteraan in de volgorde), alleen als hij er nog niet is.
INSERT INTO `ProductStatus` (`Status`, `StatusShort`, `Order`)
SELECT 'Geleverd', 'GELEVERD', COALESCE(MAX(`Order`), 0) + 1
  FROM `ProductStatus`
HAVING SUM(UPPER(TRIM(`Status`)) = 'GELEVERD' OR UPPER(TRIM(COALESCE(`StatusShort`, ''))) = 'GELEVERD') = 0;

-- Inkoopfactuur die vanzelf uit een verkoopfactuur van een eigen BV is gemaakt (Invoices.Invoice-id).
ALTER TABLE `FacturenInkomend`
    ADD COLUMN IF NOT EXISTS `VerkoopFactuurID` INT NULL;

ALTER TABLE `FacturenInkomend`
    ADD INDEX IF NOT EXISTS `IX_FacturenInkomend_Verkoop` (`VerkoopFactuurID`);

-- Controle:
-- SELECT * FROM `ProductStatus` ORDER BY `Order`;
