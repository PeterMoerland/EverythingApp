
-- ===========================================================================
--  Energie: de hoogste stroom en de laagste en hoogste spanning per fase per dag (wens gebruiker 30-11-2026).
--  De app leest de slimme meter elke 10 seconden en houdt per dag het maximum per fase bij, met het tijdstip.
--  Een regel per dag; de app toont de laatste 31 dagen, oudere regels blijven staan.
--
--  L1, L2, L3    hoogste stroom in ampere op die dag
--  L1Tijd ...    het tijdstip waarop die viel
--  U1Min, U1Max   laagste en hoogste spanning in volt op die dag (L1; U2 en U3 voor de andere fasen); leeg = niet gemeten
--  Berekend      1 = de meter geeft geen stroom per fase; de waarde is vermogen gedeeld door spanning
--                (alleen het werkzame deel, dus aan de lage kant). 0 = de stroom uit het telegram van de meter.
--
--  Eenmalig uitvoeren op de MDE-database. Voegt alleen toe; veilig om nog eens te draaien.
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `EnergiePiekstroom` (
    `Datum`     DATE          NOT NULL,
    `L1`        DECIMAL(7,2)  NOT NULL DEFAULT 0,
    `L2`        DECIMAL(7,2)  NOT NULL DEFAULT 0,
    `L3`        DECIMAL(7,2)  NOT NULL DEFAULT 0,
    `L1Tijd`    TIME          NULL,
    `L2Tijd`    TIME          NULL,
    `L3Tijd`    TIME          NULL,
    `Berekend`  TINYINT(1)    NOT NULL DEFAULT 0,
    `U1Min`     DECIMAL(5,1)  NULL,
    `U1Max`     DECIMAL(5,1)  NULL,
    `U2Min`     DECIMAL(5,1)  NULL,
    `U2Max`     DECIMAL(5,1)  NULL,
    `U3Min`     DECIMAL(5,1)  NULL,
    `U3Max`     DECIMAL(5,1)  NULL,
    PRIMARY KEY (`Datum`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Terugdraaien:
-- DROP TABLE `EnergiePiekstroom`;
