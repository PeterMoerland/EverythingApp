-- ===========================================================================
--  Voorraad van exemplaren (robots en halffabricaten), wens Peter 21-12-2026:
--    - een exemplaar dat gereed is (status Product gereed), niet ingebouwd, niet geleverd en niet gewist, staat op
--      voorraad: +1 op het artikel van zijn type (ProductNameExtra.ArtikelID) op een plek van MPR;
--    - de plek: de vaste plek van het type (ProductNameExtra.VoorraadLocationID), bij gereed melden aan te passen;
--    - inbouwen, leveren, terugzetten of wissen boekt hem weer uit (-1 op dezelfde plek).
--  ProductVoorraad houdt per exemplaar bij of en waar hij nu meetelt, zodat elke route hetzelfde rekent en niets dubbel telt.
--  Voegt alleen toe. Eenmalig uitvoeren, NA Productieplanning_MariaDB.sql. Veilig om nog eens te draaien.
-- ===========================================================================

ALTER TABLE `ProductNameExtra`
    ADD COLUMN IF NOT EXISTS `VoorraadLocationID` INT NULL;              -- Locations.LocationID: vaste plek van dit type

CREATE TABLE IF NOT EXISTS `ProductVoorraad` (
    `ProductenID`        INT NOT NULL,             -- Producten.ProductenID; een rij = dit exemplaar telt nu mee in de voorraad
    `ArtikelID`          INT NOT NULL,
    `LocationID`         INT NOT NULL,
    `VoorraadStatusID`   INT NULL,
    `VoorraadMutatiesID` INT NULL,                 -- de inboeking
    `Op`                 DATETIME NOT NULL,
    `Door`               INT NULL,
    PRIMARY KEY (`ProductenID`),
    KEY `IX_ProductVoorraad_Artikel` (`ArtikelID`, `LocationID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Soort voorraadmutatie voor productie (gereed melden, inbouwen), naast Binnenkomende goederen / Handcorrectie / Orderpicking / Geleverd.
INSERT INTO `VoorraadMutatieEvent` (`EventNaam`, `EventAfkorting`)
SELECT 'Productie', 'PRODUCTIE' FROM DUAL
 WHERE NOT EXISTS (SELECT 1 FROM `VoorraadMutatieEvent` WHERE `EventAfkorting` = 'PRODUCTIE');
