-- De verstopte kerstman (idee van Peter, 2-12-2026): wie hem op welke dag gevonden heeft.
-- Van 1 december tot en met 1 januari zit er elke dag op een andere pagina van de app een kerstmannetje; wie hem
-- aanklikt staat die dag op het lijstje (Services/Kerstman.cs, Components/KerstmanSpel.razor).
--
-- Zonder deze tabel werkt het spel ook, maar dan staat het lijstje alleen in het geheugen van de app en is het weg
-- na een herstart (en is er geen stand over de maand). Mag vaker draaien.
--
-- Terugdraaien: DROP TABLE `KerstVondsten`;

CREATE TABLE IF NOT EXISTS `KerstVondsten` (
    `Dag`          DATE         NOT NULL,
    `WerknemerID`  INT          NOT NULL,
    `Naam`         VARCHAR(100) NOT NULL COMMENT 'de naam zoals hij op het lijstje staat',
    `Op`           DATETIME     NOT NULL,
    PRIMARY KEY (`Dag`, `WerknemerID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
