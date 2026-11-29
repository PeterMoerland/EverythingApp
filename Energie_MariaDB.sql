-- ===========================================================================
--  Energie (Gebouwbeheer > Energie, /gebouw/energie; wens gebruiker 28-11-2026): het verbruik van stroom en gas
--  bijhouden uit de slimme meter (P1-poort, Xemex Smart A1/P1 Connect op het netwerk).
--
--  EnergieStanden: elke vijf minuten de tellerstanden van de meter. Verbruik is altijd het verschil tussen twee
--  standen, dus een tijd zonder verbinding geeft geen fout in de totalen.
--  EnergieTarieven: de prijzen per kWh en per m3, met de datum vanaf wanneer ze gelden (voor de kosten).
--
--  Eenmalig uitvoeren op de MDE-database. Voegt alleen toe; veilig om nog eens te draaien.
-- ===========================================================================

CREATE TABLE IF NOT EXISTS `EnergieStanden` (
    `Tijd`      DATETIME       NOT NULL,                 -- moment van uitlezen (lokale tijd van de server)
    `AfnameT1`  DECIMAL(12,3)  NOT NULL,                 -- kWh afgenomen, tarief 1 (dal)
    `AfnameT2`  DECIMAL(12,3)  NOT NULL,                 -- kWh afgenomen, tarief 2 (normaal)
    `TerugT1`   DECIMAL(12,3)  NOT NULL DEFAULT 0,       -- kWh teruggeleverd, tarief 1
    `TerugT2`   DECIMAL(12,3)  NOT NULL DEFAULT 0,       -- kWh teruggeleverd, tarief 2
    `Gas`       DECIMAL(12,3)  NULL,                     -- m3 (stand van de gasmeter); leeg = geen gasmeter gekoppeld
    `Vermogen`  INT            NOT NULL DEFAULT 0,       -- W op dat moment; negatief = teruglevering
    PRIMARY KEY (`Tijd`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `EnergieTarieven` (
    `TariefID`  INT            NOT NULL AUTO_INCREMENT,
    `Vanaf`     DATE           NOT NULL,                 -- geldt vanaf deze dag, tot het volgende tarief
    `StroomT1`  DECIMAL(8,5)   NOT NULL DEFAULT 0,       -- euro per kWh afname, tarief 1 (dal)
    `StroomT2`  DECIMAL(8,5)   NOT NULL DEFAULT 0,       -- euro per kWh afname, tarief 2 (normaal)
    `TerugT1`   DECIMAL(8,5)   NOT NULL DEFAULT 0,       -- euro per kWh teruglevering, tarief 1
    `TerugT2`   DECIMAL(8,5)   NOT NULL DEFAULT 0,       -- euro per kWh teruglevering, tarief 2
    `Gas`       DECIMAL(8,5)   NOT NULL DEFAULT 0,       -- euro per m3
    PRIMARY KEY (`TariefID`),
    UNIQUE KEY `UX_EnergieTarieven_Vanaf` (`Vanaf`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
