-- Materiaallijst, stap 3: reserveren uit voorraad (overleg Peter 5-12-2026).
-- Een reservering zegt: zoveel van dit artikel uit de vrije voorraad is toegezegd aan deze werkorder.
-- Een regel per werkorder en artikel; bij uitgeven op de werkorder gaat het aantal omlaag en bij 0 verdwijnt de regel.
-- Voegt alleen toe en mag vaker draaien. Terugdraaien: DROP TABLE `MateriaalReservering`;

CREATE TABLE IF NOT EXISTS `MateriaalReservering` (
  `MateriaalReserveringID` int NOT NULL AUTO_INCREMENT,
  `WerkorderID`            int NOT NULL,
  `ArtikelID`              int NOT NULL,
  `Aantal`                 double NOT NULL DEFAULT 0,
  `GereserveerdDoor`       int NULL,
  `GereserveerdOp`         datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `last_updated`           timestamp NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (`MateriaalReserveringID`),
  UNIQUE KEY `UX_MateriaalReservering` (`WerkorderID`, `ArtikelID`),
  KEY `IX_MateriaalReservering_Artikel` (`ArtikelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
