-- ===========================================================================
--  Materiaallijst per werkorder (Projecten ▸ werkorder ▸ tab Materiaal), stap 1 van projectmaterialen
--  (overleg Peter 5-12-2026): wat er voor een werkorder nodig is, naast wat er besteld en binnen is.
--
--  MateriaalLijst  : één kop per werkorder; hierin staat wanneer de prijzen bevroren zijn (bij opdracht).
--  MateriaalRegel  : de behoefte. Alleen artikelen uit Artikelen. Bron MAN = handmatig; INV (Inventor) en
--                    SEE (SEE Electrical) volgen in stap 2 en vullen dan MateriaalImportID en Herkomst.
--                    PrijsPerStuk is leeg zolang de lijst niet bevroren is (de prijs loopt dan mee met het
--                    artikel); bij bevriezen wordt hij ingevuld, een regel van daarna krijgt de prijs van die dag.
--
--  De oude tabel ProjectMaterials (Access) blijft wat hij nu is: uit voorraad uitgegeven op een werkorder.
--  De nacalculatie leest die als kosten en verandert niet.
--
--  Eenmalig uitvoeren op de MDE-database. Veilig om nog eens te draaien. Voegt alleen toe.
--  Terugdraaien: DROP TABLE `MateriaalRegel`; DROP TABLE `MateriaalLijst`;
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `MateriaalLijst` (
    `WerkorderID`       INT NOT NULL,                  -- Workorders.Werkbon-id
    `PrijsBevrorenOp`   DATETIME NULL,                 -- leeg = prijzen lopen mee met de artikelprijs
    `PrijsBevrorenDoor` INT NULL,                      -- Werknemers.Werknemer-id
    `AangemaaktOp`      DATETIME NOT NULL,
    `AangemaaktDoor`    INT NULL,
    PRIMARY KEY (`WerkorderID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `MateriaalRegel` (
    `MateriaalRegelID`  INT NOT NULL AUTO_INCREMENT,
    `WerkorderID`       INT NOT NULL,                  -- Workorders.Werkbon-id
    `ArtikelID`         INT NOT NULL,                  -- Artikelen.ArtikelID
    `Aantal`            DOUBLE NOT NULL DEFAULT 0,     -- nodig, in stuks
    `Bron`              VARCHAR(5) NOT NULL DEFAULT 'MAN',   -- MAN, INV, SEE
    `MateriaalImportID` INT NULL,                      -- stap 2: de import (versie) waar de regel uit komt
    `Herkomst`          VARCHAR(200) NOT NULL DEFAULT '',    -- stap 2: sub-assemblage (Inventor) of kast/locatie (SEE)
    `HerkomstArtikelID` INT NULL,                      -- stap 2: het artikel van die sub-assemblage
    `PrijsPerStuk`      DECIMAL(14,4) NULL,            -- begrote inkoopprijs; leeg = nog niet bevroren
    `PrijsOp`           DATETIME NULL,                 -- wanneer die prijs is vastgelegd
    `Opmerking`         VARCHAR(200) NOT NULL DEFAULT '',
    `Vervallen`         TINYINT(1) NOT NULL DEFAULT 0, -- stap 2: vervangen door een nieuwere import
    `AangemaaktOp`      DATETIME NOT NULL,
    `AangemaaktDoor`    INT NULL,
    `GewijzigdOp`       DATETIME NULL,
    `GewijzigdDoor`     INT NULL,
    PRIMARY KEY (`MateriaalRegelID`),
    KEY `IX_MateriaalRegel_Werkorder` (`WerkorderID`, `ArtikelID`),
    KEY `IX_MateriaalRegel_Artikel` (`ArtikelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
