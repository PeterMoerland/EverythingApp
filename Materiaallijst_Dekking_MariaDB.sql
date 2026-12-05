-- Materiaallijst, stap 4: samen bestellen over werkorders (overleg Peter 5-12-2026).
-- Een dekking zegt: van wat op de dragende werkorder (BronWerkorderID) voor dit artikel aangevraagd of besteld is,
-- is zoveel bedoeld voor een andere werkorder (WerkorderID). De koppeling hangt aan werkorder + artikel en niet aan de
-- batchregel: inkooporders worden in Access uit de orderbatch gemaakt en dan is de batchregel weg.
-- Voegt alleen toe en mag vaker draaien. Terugdraaien: DROP TABLE `MateriaalDekking`;

CREATE TABLE IF NOT EXISTS `MateriaalDekking` (
  `MateriaalDekkingID` int NOT NULL AUTO_INCREMENT,
  `BronWerkorderID`    int NOT NULL,
  `ArtikelID`          int NOT NULL,
  `WerkorderID`        int NOT NULL,
  `Aantal`             double NOT NULL DEFAULT 0,
  `ToegevoegdDoor`     int NULL,
  `ToegevoegdOp`       datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `last_updated`       timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`MateriaalDekkingID`),
  UNIQUE KEY `UX_MateriaalDekking` (`BronWerkorderID`, `ArtikelID`, `WerkorderID`),
  KEY `IX_MateriaalDekking_Werkorder` (`WerkorderID`, `ArtikelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
