-- Naam van een producttype van 15 naar 30 tekens (wens Peter, 10-12-2026; "MPR-1-Firstbtch" paste niet voluit).
-- Alleen de breedte verandert; NOT NULL, de standaardwaarde '' en de unieke index blijven zoals ze zijn.
-- De app leest de breedte zelf uit de database: voor dit script blijft 15 de grens, erna is het 30.
-- Mag vaker draaien. Terugdraaien kan alleen zolang geen naam langer is dan 15 tekens.

ALTER TABLE `ProductNames`
  MODIFY `ProductName` varchar(30) CHARACTER SET utf8mb3 COLLATE utf8mb3_general_ci NOT NULL DEFAULT '';

-- Nakijken:
-- SHOW COLUMNS FROM `ProductNames` LIKE 'ProductName';
