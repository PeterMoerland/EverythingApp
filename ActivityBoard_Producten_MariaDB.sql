-- ===========================================================================
--  Activity board (punt van Kees, 15-12-2026): een kaartje koppelen aan een of meer exemplaren (een robot, een print).
--  Het kaartje blijft de plek waar het punt wordt bijgehouden; bij het exemplaar staat het tussen de TODO's en telt het
--  mee als open punt zolang het kaartje niet klaar is. Wordt het kaartje klaar, dan komt er een regel in de historie
--  van elk gekoppeld exemplaar; GemeldStatus onthoudt voor welke status dat al gedaan is.
--
--  Na ActivityBoard_MariaDB.sql uitvoeren. Veilig om nog eens te draaien. Zonder dit script werkt alles gewoon door;
--  op het kaartje en bij het exemplaar staat dan dat dit script nog uitgevoerd moet worden.
--
--  Terugdraaien: DROP TABLE `ActivityBoardActProducten`;
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `ActivityBoardActProducten` (
  `ActiviteitID`  INT NOT NULL,
  `ProductID`     INT NOT NULL,
  `GekoppeldDoor` INT NULL,
  `GekoppeldOp`   DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `GemeldStatus`  VARCHAR(30) NULL,
  PRIMARY KEY (`ActiviteitID`, `ProductID`),
  KEY `IX_ActProducten_Product` (`ProductID`),
  CONSTRAINT `FK_ActProducten_Activiteit` FOREIGN KEY (`ActiviteitID`)
      REFERENCES `ActivityBoardActiviteiten` (`ActiviteitID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
