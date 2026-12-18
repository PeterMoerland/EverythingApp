-- ===========================================================================
--  Storingslog (Service ▸ Storingen; opzet van Stefan, ingebouwd 18-12-2026).
--  Elke storing waarvoor een klant contact opneemt wordt vastgelegd, zodat er later gezocht kan worden op
--  vergelijkbare storingen en de oplossing van toen.
--
--  1. Storingen: de melding zelf. Klant = een relatie (RelatieID), machine = een exemplaar uit Producten (ProductID)
--     of vrije tekst, contactpersoon = een contactpersoon van de relatie of vrije tekst, behandelaar = een werknemer.
--     De namen staan er ook als tekst bij (KlantNaam, Machine, ContactNaam): zo blijft een oude storing leesbaar als
--     de relatie of het exemplaar later verandert, en zo doorzoekt het zoekvak ze zonder andere tabellen.
--  2. StoringActies: de tijdlijn (wie, wanneer, wat gedaan of geconstateerd).
--  3. StoringOnderdelen: wat er werkelijk in handen was (soort, merk uit de merkenlijst van Artikelen, typenummer).
--  4. StoringOnderdeelSoorten: de lijst met soorten (servomotor, encoder ...); een naam komt er een keer in voor,
--     ook als hij anders geschreven wordt (NaamGenormaliseerd).
--  5. Documenten en foto's staan in de filestore: soort 347 bij het probleem, 348 bij de oplossing, MasterID = StoringID.
--
--  Het zoeken gebruikt de FULLTEXT-indexen hieronder. De kolommen in MATCH(...) in Services/Storingslog.cs moeten
--  precies die van de index zijn; wijken ze af, dan geeft de database een fout.
--
--  Uitvoeren op de MDE-database. Meerdere keren draaien kan geen kwaad; er wordt niets gewijzigd aan bestaande tabellen.
--  Zonder dit script staat de pagina er wel, met de melding dat de tabellen ontbreken.
--
--  Terugdraaien (alles van het storingslog weg, ook wat erin staat):
--      DROP TABLE IF EXISTS `StoringOnderdelen`, `StoringActies`, `StoringOnderdeelSoorten`, `Storingen`;
--      DELETE FROM `FileStoreType` WHERE `FilestoreTypeID` IN (347, 348);   -- alleen als er geen bestanden van die soort zijn
-- ===========================================================================

INSERT IGNORE INTO `FileStoreType` (`FilestoreTypeID`, `FileStoreTypeDescription`) VALUES (347, 'Storing: document bij het probleem');
INSERT IGNORE INTO `FileStoreType` (`FilestoreTypeID`, `FileStoreTypeDescription`) VALUES (348, 'Storing: document bij de oplossing');

CREATE TABLE IF NOT EXISTS `Storingen` (
    `StoringID`       INT NOT NULL AUTO_INCREMENT,
    `RelatieID`       INT NULL,
    `KlantNaam`       VARCHAR(200) NOT NULL DEFAULT '',
    `ProductID`       INT NULL,
    `Machine`         VARCHAR(200) NOT NULL DEFAULT '',
    `ContactID`       INT NULL,
    `ContactNaam`     VARCHAR(150) NOT NULL DEFAULT '',
    `ContactTelefoon` VARCHAR(60) NOT NULL DEFAULT '',
    `ContactMail`     VARCHAR(150) NOT NULL DEFAULT '',
    `ProjectID`       INT NULL,
    `BehandelaarID`   INT NULL,
    `Status`          VARCHAR(20) NOT NULL DEFAULT 'nieuw',
    `Titel`           VARCHAR(200) NOT NULL,
    `Probleem`        TEXT NOT NULL,
    `Oplossing`       TEXT NULL,
    `AangemeldOp`     DATETIME NOT NULL,
    `AangemeldDoor`   INT NULL,
    `AfgeslotenOp`    DATETIME NULL,
    `GewijzigdOp`     DATETIME NOT NULL,
    `GewijzigdDoor`   INT NULL,
    PRIMARY KEY (`StoringID`),
    KEY `IX_Storingen_Relatie` (`RelatieID`),
    KEY `IX_Storingen_Product` (`ProductID`),
    KEY `IX_Storingen_Project` (`ProjectID`),
    KEY `IX_Storingen_Status` (`Status`, `AangemeldOp`),
    FULLTEXT KEY `FT_Storingen_Tekst` (`Titel`, `Probleem`, `Oplossing`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `StoringActies` (
    `ActieID`      INT NOT NULL AUTO_INCREMENT,
    `StoringID`    INT NOT NULL,
    `WerknemerID`  INT NULL,
    `Moment`       DATETIME NOT NULL,
    `Omschrijving` TEXT NOT NULL,
    PRIMARY KEY (`ActieID`),
    KEY `IX_StoringActies_Storing` (`StoringID`, `Moment`),
    FULLTEXT KEY `FT_StoringActies_Omschrijving` (`Omschrijving`),
    CONSTRAINT `FK_StoringActies_Storing` FOREIGN KEY (`StoringID`) REFERENCES `Storingen` (`StoringID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `StoringOnderdeelSoorten` (
    `SoortID`            INT NOT NULL AUTO_INCREMENT,
    `Naam`               VARCHAR(100) NOT NULL,
    `NaamGenormaliseerd` VARCHAR(100) NOT NULL,
    PRIMARY KEY (`SoortID`),
    UNIQUE KEY `UX_StoringOnderdeelSoorten_Naam` (`NaamGenormaliseerd`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `StoringOnderdelen` (
    `OnderdeelID` INT NOT NULL AUTO_INCREMENT,
    `StoringID`   INT NOT NULL,
    `SoortID`     INT NOT NULL,
    `MerkID`      INT NULL,
    `MerkNaam`    VARCHAR(100) NOT NULL DEFAULT '',
    `Typenummer`  VARCHAR(100) NOT NULL DEFAULT '',
    PRIMARY KEY (`OnderdeelID`),
    KEY `IX_StoringOnderdelen_Storing` (`StoringID`),
    KEY `IX_StoringOnderdelen_Soort` (`SoortID`),
    KEY `IX_StoringOnderdelen_Type` (`Typenummer`),
    CONSTRAINT `FK_StoringOnderdelen_Storing` FOREIGN KEY (`StoringID`) REFERENCES `Storingen` (`StoringID`) ON DELETE CASCADE,
    CONSTRAINT `FK_StoringOnderdelen_Soort` FOREIGN KEY (`SoortID`) REFERENCES `StoringOnderdeelSoorten` (`SoortID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
