-- ===========================================================================
--  Bedrijfsvakantie (punt van Freek, 14-12-2026; per jaar in te geven op wens van Peter): de vaste vakantieperiodes
--  van het bedrijf, die in de Planning als een lichtrode band staan. In te vullen bij Beheer ▸ Bedrijfsvakantie.
--
--  Zonder dit script (of voor een jaar waar niets is ingevuld) rekent de app met de standaard: week 30 t/m 33 en
--  25 december t/m 1 januari. Een periode hoort bij het jaar waarin hij begint. Veilig om nog eens te draaien.
--
--  Terugdraaien: DROP TABLE `Bedrijfsvakanties`;
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `Bedrijfsvakanties` (
  `Id`   INT NOT NULL AUTO_INCREMENT,
  `Jaar` INT NOT NULL,
  `Naam` VARCHAR(60) NOT NULL DEFAULT '',
  `Van`  DATE NOT NULL,
  `Tot`  DATE NOT NULL,
  PRIMARY KEY (`Id`),
  KEY `IX_Bedrijfsvakanties_Jaar` (`Jaar`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
