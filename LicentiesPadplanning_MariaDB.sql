-- ============================================================================================================
--  Tools > Licenties > Padplanning (2-12-2026): de License Manager van MPR PathPlanning in de MDE-app.
--  Opzet van Arnold (LICENSE-WEB-SPEC.md, 1-12-2026): klant > project > machine > pc, aanvragen, uitgegeven
--  licenties, ondertekensleutels (alleen de publieke) en een logboek. De gegevens van het bureaubladprogramma
--  (database.json, eventlog.txt en de map Licenses) neem je daarna op het scherm een keer over
--  (Tools > Licenties > Padplanning > Overzetten); dit script maakt alleen de lege tabellen.
--
--  Mag vaker draaien: maakt alleen wat er nog niet is.
--  De id's zijn de GUID's uit het bureaubladprogramma (tekst van 36 tekens), zodat het logboek blijft kloppen.
--  De privésleutel staat NIET in de database: die blijft een versleuteld bestand in de map
--  Licenties:PadplanningMap\keys (appsettings.json), en het wachtwoord typt wie een licentie uitgeeft.
--
--  Terugdraaien (alles weg, in deze volgorde):
--    DROP TABLE PpLicLogboek, PpLicLicenties, PpLicAanvragen, PpLicHardware, PpLicMachines, PpLicProjecten,
--               PpLicKlanten, PpLicSleutels;
-- ============================================================================================================

CREATE TABLE IF NOT EXISTS `PpLicKlanten` (
    `KlantID`      CHAR(36)     NOT NULL,
    `Naam`         VARCHAR(100) NOT NULL,
    `Contact`      VARCHAR(200) NULL,
    `Notities`     TEXT         NULL,
    `Gemaakt`      DATETIME     NULL,
    `GemaaktDoor`  VARCHAR(64)  NULL,
    PRIMARY KEY (`KlantID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `PpLicProjecten` (
    `ProjectID`    CHAR(36)     NOT NULL,
    `KlantID`      CHAR(36)     NOT NULL,
    `Naam`         VARCHAR(100) NOT NULL,
    `Locatie`      VARCHAR(100) NOT NULL DEFAULT '' COMMENT 'komt als Location in de licentie',
    `Integrator`   VARCHAR(100) NOT NULL DEFAULT '' COMMENT 'komt als Integrator in de licentie',
    `Notities`     TEXT         NULL,
    `Gemaakt`      DATETIME     NULL,
    `GemaaktDoor`  VARCHAR(64)  NULL,
    PRIMARY KEY (`ProjectID`),
    KEY `ix_pplic_project_klant` (`KlantID`),
    CONSTRAINT `fk_pplic_project_klant` FOREIGN KEY (`KlantID`) REFERENCES `PpLicKlanten` (`KlantID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `PpLicMachines` (
    `MachineID`    CHAR(36)     NOT NULL,
    `ProjectID`    CHAR(36)     NOT NULL,
    `Naam`         VARCHAR(100) NOT NULL COMMENT 'komt als MachineName in de licentie',
    `Notities`     TEXT         NULL,
    `Gemaakt`      DATETIME     NULL,
    `GemaaktDoor`  VARCHAR(64)  NULL,
    PRIMARY KEY (`MachineID`),
    KEY `ix_pplic_machine_project` (`ProjectID`),
    CONSTRAINT `fk_pplic_machine_project` FOREIGN KEY (`ProjectID`) REFERENCES `PpLicProjecten` (`ProjectID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Een regel per pc van een machine; precies een met Status Active per machine.
CREATE TABLE IF NOT EXISTS `PpLicHardware` (
    `HardwareID`     CHAR(36)     NOT NULL,
    `MachineID`      CHAR(36)     NOT NULL,
    `Vingerafdruk`   CHAR(36)     NOT NULL COMMENT 'de Machine ID van de applicatie',
    `Versie`         INT          NOT NULL DEFAULT 0 COMMENT 'MachineIdVersion (0, 1 of 2)',
    `SmbiosHash`     VARCHAR(64)  NULL,
    `GuidHash`       VARCHAR(64)  NULL,
    `SysDiskHash`    VARCHAR(64)  NULL,
    `FysDiskHash`    VARCHAR(64)  NULL,
    `MacHash`        VARCHAR(64)  NULL,
    `Bron`           VARCHAR(100) NULL,
    `Computernaam`   VARCHAR(100) NULL,
    `Vm`             TINYINT(1)   NOT NULL DEFAULT 0,
    `VmHypervisor`   VARCHAR(100) NULL,
    `VmFabrikant`    VARCHAR(100) NULL,
    `VmModel`        VARCHAR(100) NULL,
    `Status`         VARCHAR(16)  NOT NULL DEFAULT 'Active' COMMENT 'Active | Replaced',
    `EerstGezien`    DATETIME     NULL,
    `Vervangen`      DATETIME     NULL,
    PRIMARY KEY (`HardwareID`),
    UNIQUE KEY `uq_pplic_vingerafdruk` (`Vingerafdruk`),
    KEY `ix_pplic_hardware_machine` (`MachineID`),
    CONSTRAINT `fk_pplic_hardware_machine` FOREIGN KEY (`MachineID`) REFERENCES `PpLicMachines` (`MachineID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `PpLicAanvragen` (
    `AanvraagID`     CHAR(36)     NOT NULL,
    `HardwareID`     CHAR(36)     NOT NULL,
    `VerzoekID`      CHAR(36)     NULL COMMENT 'RequestId uit het aanvraagbestand',
    `Ontvangen`      DATETIME     NULL,
    `OntvangenDoor`  VARCHAR(64)  NULL,
    `Json`           MEDIUMTEXT   NOT NULL COMMENT 'het aanvraagbestand, ongewijzigd',
    `AppVersie`      VARCHAR(100) NULL,
    `IniVersie`      VARCHAR(100) NULL,
    `OsVersie`       VARCHAR(100) NULL,
    `Opmerking`      TEXT         NULL,
    `Handmatig`      TINYINT(1)   NOT NULL DEFAULT 0,
    PRIMARY KEY (`AanvraagID`),
    KEY `ix_pplic_aanvraag_hardware` (`HardwareID`),
    CONSTRAINT `fk_pplic_aanvraag_hardware` FOREIGN KEY (`HardwareID`) REFERENCES `PpLicHardware` (`HardwareID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Alleen de publieke sleutel; waar de privésleutel staat volgt uit de instelling Licenties:PadplanningMap.
CREATE TABLE IF NOT EXISTS `PpLicSleutels` (
    `SleutelID`        VARCHAR(64)  NOT NULL,
    `PubliekeSleutel`  TEXT         NOT NULL COMMENT 'SPKI, Base64: de waarde die in de applicatie staat',
    `Gemaakt`          DATETIME     NULL,
    `GemaaktDoor`      VARCHAR(64)  NULL,
    `Status`           VARCHAR(16)  NOT NULL DEFAULT 'Active' COMMENT 'Active | Retired',
    PRIMARY KEY (`SleutelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Een ondertekende licentie verandert nooit; alleen Status gaat vooruit (Active > Superseded > Revoked).
CREATE TABLE IF NOT EXISTS `PpLicLicenties` (
    `ID`             CHAR(36)     NOT NULL,
    `LicentieID`     CHAR(36)     NOT NULL COMMENT 'LicenseId in de licentie',
    `HardwareID`     CHAR(36)     NOT NULL,
    `AanvraagID`     CHAR(36)     NULL,
    `Type`           VARCHAR(8)   NOT NULL COMMENT 'Full | Trial',
    `Uitgegeven`     DATE         NOT NULL,
    `GeldigTot`      DATE         NULL COMMENT 'leeg bij Full',
    `Vm`             TINYINT(1)   NOT NULL DEFAULT 0 COMMENT 'AllowVirtualMachine, altijd 0',
    `SleutelID`      VARCHAR(64)  NOT NULL,
    `Payload`        TEXT         NOT NULL COMMENT 'de ondertekende tekst (payload.txt)',
    `Sha256`         CHAR(64)     NOT NULL,
    `Handtekening`   VARCHAR(200) NOT NULL,
    `Bestand`        BLOB         NOT NULL COMMENT 'PathPlanning.lic, byte voor byte zoals verstuurd',
    `Status`         VARCHAR(16)  NOT NULL DEFAULT 'Active' COMMENT 'Active | Superseded | Revoked',
    `Door`           VARCHAR(64)  NULL,
    `Reden`          TEXT         NULL,
    `Notities`       TEXT         NULL,
    `Map`            VARCHAR(400) NULL COMMENT 'de archiefmap op de schijf (alleen bij overgezette licenties)',
    PRIMARY KEY (`ID`),
    UNIQUE KEY `uq_pplic_licentie` (`LicentieID`),
    KEY `ix_pplic_licentie_hardware` (`HardwareID`, `Uitgegeven`),
    CONSTRAINT `fk_pplic_licentie_hardware` FOREIGN KEY (`HardwareID`) REFERENCES `PpLicHardware` (`HardwareID`),
    CONSTRAINT `fk_pplic_licentie_sleutel` FOREIGN KEY (`SleutelID`) REFERENCES `PpLicSleutels` (`SleutelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Logboek: er komt alleen bij, de app wijzigt of wist hier niets.
CREATE TABLE IF NOT EXISTS `PpLicLogboek` (
    `LogID`          BIGINT       NOT NULL AUTO_INCREMENT,
    `Op`             DATETIME     NOT NULL,
    `Door`           VARCHAR(64)  NOT NULL DEFAULT '',
    `Gebeurtenis`    VARCHAR(32)  NOT NULL COMMENT 'LicenseIssued, RequestImported, ... (de namen van het bureaubladprogramma)',
    `LicentieID`     CHAR(36)     NULL,
    `Vingerafdruk`   CHAR(36)     NULL,
    `KlantID`        CHAR(36)     NULL,
    `Tekst`          TEXT         NULL,
    PRIMARY KEY (`LogID`),
    KEY `ix_pplic_log_op` (`Op`),
    KEY `ix_pplic_log_vingerafdruk` (`Vingerafdruk`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
