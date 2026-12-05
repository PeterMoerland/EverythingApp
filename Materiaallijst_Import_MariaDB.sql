-- ===========================================================================
--  Materiaallijst vullen vanuit Inventor en SEE Electrical (Projecten ▸ werkorder ▸ tab Materiaal), stap 2 van
--  projectmaterialen (overleg Peter 5-12-2026). Hoort bij Materiaallijst_MariaDB.sql (eerst die draaien).
--
--  MateriaalImport      : één keer inlezen van een samenstelling uit Inventor of een project uit SEE Electrical op een
--                         werkorder. Dezelfde bron en naam nog eens inlezen geeft een volgende versie; na goedkeuren
--                         vervangt die de vorige (Status: 0 = concept, 1 = goedgekeurd, 2 = vervangen of ingetrokken).
--                         Factor = hoe vaak de samenstelling in deze werkorder zit.
--  MateriaalImportRegel : wat er in de bron stond, plat: per artikel en herkomst (sub-assemblage of kast/locatie) het
--                         aantal voor één stuk. ArtikelID leeg = nog koppelen; Genegeerd = telt niet mee.
--
--  Bij goedkeuren komen de regels als MateriaalRegel (Bron INV of SEE) op de lijst en vervallen die van de vorige versie.
--
--  Eenmalig uitvoeren op de MDE-database. Veilig om nog eens te draaien. Voegt alleen toe.
--  Terugdraaien: DROP TABLE `MateriaalImportRegel`; DROP TABLE `MateriaalImport`;
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `MateriaalImport` (
    `MateriaalImportID`        INT NOT NULL AUTO_INCREMENT,
    `WerkorderID`              INT NOT NULL,                  -- Workorders.Werkbon-id
    `Bron`                     VARCHAR(5) NOT NULL,           -- INV of SEE
    `Naam`                     VARCHAR(200) NOT NULL,         -- bestandsnaam van de samenstelling of het SEE-project
    `Versie`                   INT NOT NULL DEFAULT 1,
    `Factor`                   DOUBLE NOT NULL DEFAULT 1,     -- aantal keer in deze werkorder
    `InventorAssemblyExportID` INT NULL,                      -- de export waar een Inventor-import uit komt
    `Status`                   TINYINT NOT NULL DEFAULT 0,    -- 0 concept, 1 goedgekeurd, 2 vervangen of ingetrokken
    `AangemaaktOp`             DATETIME NOT NULL,
    `AangemaaktDoor`           INT NULL,
    `GoedgekeurdOp`            DATETIME NULL,
    `GoedgekeurdDoor`          INT NULL,
    PRIMARY KEY (`MateriaalImportID`),
    KEY `IX_MateriaalImport_Werkorder` (`WerkorderID`, `Bron`, `Naam`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `MateriaalImportRegel` (
    `MateriaalImportRegelID` INT NOT NULL AUTO_INCREMENT,
    `MateriaalImportID`      INT NOT NULL,
    `ArtikelID`              INT NULL,                        -- leeg = nog koppelen aan een artikel
    `Code`                   VARCHAR(100) NOT NULL DEFAULT '',-- partnummer (Inventor) of type (SEE)
    `Omschrijving`           VARCHAR(200) NOT NULL DEFAULT '',
    `Aantal`                 DOUBLE NOT NULL DEFAULT 0,       -- voor één stuk van de samenstelling
    `Herkomst`               VARCHAR(200) NOT NULL DEFAULT '',-- sub-assemblage of kast/locatie
    `HerkomstArtikelID`      INT NULL,                        -- het artikel van die sub-assemblage
    `Genegeerd`              TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (`MateriaalImportRegelID`),
    KEY `IX_MateriaalImportRegel_Import` (`MateriaalImportID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
