-- ===========================================================================
--  Orders tussen MDE en MPR, stap 1 (voorstel 19-12-2026, besluiten Peter):
--    - elke verkooporderregel krijgt een gevraagde en een toegezegde leverdatum en een herkomst
--      (inkopen bij een leverancier, uit eigen voorraad/productie, of dienst zonder levering);
--    - een inkooporder van de ene BV bij de andere (leverancier met Werkmaatschappij) wordt bij Besteld vanzelf
--      een verkooporder bij die andere BV; regel en kop onthouden waar ze vandaan komen;
--    - het verschuiven van een toegezegde datum wordt bewaard (VerkoopOrderDatums).
--  Voegt alleen toe; bestaande verkooporders werken ongewijzigd.
--
--  Eenmalig uitvoeren op de MDE-database, NA VerkoopOrders_MariaDB.sql. Veilig om nog eens te draaien.
-- ===========================================================================

ALTER TABLE `VerkoopOrderRegels`
    ADD COLUMN IF NOT EXISTS `GevraagdOp`   DATE NULL,                                   -- datum die de klant wil
    ADD COLUMN IF NOT EXISTS `ToegezegdOp`  DATE NULL,                                   -- datum die de leverende BV belooft (planning)
    ADD COLUMN IF NOT EXISTS `Herkomst`     VARCHAR(10) NOT NULL DEFAULT 'inkopen',      -- inkopen | voorraad | dienst
    ADD COLUMN IF NOT EXISTS `Geannuleerd`  TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS `OrderitemID`  INT NULL;                                    -- Orderitems.Orderitem-id bij de andere BV (bron)

ALTER TABLE `VerkoopOrderRegels`
    ADD INDEX IF NOT EXISTS `IX_VerkoopOrderRegels_Toegezegd` (`ToegezegdOp`),
    ADD INDEX IF NOT EXISTS `IX_VerkoopOrderRegels_Orderitem` (`OrderitemID`);

ALTER TABLE `VerkoopOrders`
    ADD COLUMN IF NOT EXISTS `InkoopOrderID` INT NULL;                                   -- Orders.Order-id bij de andere BV (bron)

ALTER TABLE `VerkoopOrders`
    ADD INDEX IF NOT EXISTS `IX_VerkoopOrders_Inkoop` (`InkoopOrderID`);

-- Historie van toegezegde datums: oud, nieuw, reden, wie, wanneer.
CREATE TABLE IF NOT EXISTS `VerkoopOrderDatums` (
    `DatumID`   INT NOT NULL AUTO_INCREMENT,
    `RegelID`   INT NOT NULL,
    `Oud`       DATE NULL,
    `Nieuw`     DATE NULL,
    `Reden`     VARCHAR(300) NULL,
    `Op`        DATETIME NOT NULL,
    `Door`      INT NULL,
    PRIMARY KEY (`DatumID`),
    KEY `IX_VerkoopOrderDatums_Regel` (`RegelID`, `Op`),
    CONSTRAINT `FK_VerkoopOrderDatums_Regel` FOREIGN KEY (`RegelID`)
        REFERENCES `VerkoopOrderRegels` (`RegelID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Bestaande regels: zonder artikel = dienst (verzendkosten e.d.), met artikel = inkopen (zoals tot nu toe);
-- gevraagde datum = de leverdatum van de kop.
UPDATE `VerkoopOrderRegels` SET `Herkomst` = 'dienst' WHERE `ArtikelID` IS NULL AND `Herkomst` = 'inkopen' AND `OrderitemID` IS NULL;
UPDATE `VerkoopOrderRegels` g JOIN `VerkoopOrders` o ON o.`VerkoopOrderID` = g.`VerkoopOrderID`
   SET g.`GevraagdOp` = o.`Leverdatum`
 WHERE g.`GevraagdOp` IS NULL AND o.`Leverdatum` IS NOT NULL;

-- Controle: wie bij MPR toezeggingen doet heeft het recht Verkoop (Werknemers ▸ Status ▸ Verkooporders).
-- SELECT `Werknemer-id`, `NaamVoluit` FROM `Werknemers` WHERE `Verkoop` <> 0;
