-- ===========================================================================
--  Verlof (Werknemers > Verlof, /verlof; wens gebruiker 28-11-2026): werknemers vragen vrije dagen aan, iemand met het
--  recht MagVerlofGoedkeuren (of Directie) keurt goed of wijst af, en een kalender laat zien wie wanneer weg is.
--  Stap 2 (later): een goedgekeurde aanvraag doorgeven aan de loonadministratie (Loket); de kolommen staan er al.
--
--  Eenmalig uitvoeren op de MDE-database. Voegt alleen toe; veilig om nog eens te draaien.
-- ===========================================================================

-- Het recht om aanvragen te beoordelen (en verlof voor een collega in te voeren).
ALTER TABLE `Werknemers`
    ADD COLUMN IF NOT EXISTS `MagVerlofGoedkeuren` TINYINT(1) NOT NULL DEFAULT 0;

CREATE TABLE IF NOT EXISTS `Verlofaanvragen` (
    `VerlofID`        INT          NOT NULL AUTO_INCREMENT,
    `WerknemerID`     INT          NOT NULL,                              -- voor wie (Werknemers.`Werknemer-id`)
    `Soort`           VARCHAR(30)  NOT NULL DEFAULT 'Vakantie',           -- Vakantie, Bijzonder verlof, Onbetaald verlof
    `Van`             DATE         NOT NULL,
    `VanMiddag`       TINYINT(1)   NOT NULL DEFAULT 0,                    -- 1 = de eerste dag pas vanaf de middag
    `Tot`             DATE         NOT NULL,                              -- tot en met
    `TotOchtend`      TINYINT(1)   NOT NULL DEFAULT 0,                    -- 1 = de laatste dag alleen de ochtend
    `Toelichting`     VARCHAR(500) NOT NULL DEFAULT '',
    `Status`          VARCHAR(20)  NOT NULL DEFAULT 'Aangevraagd',        -- Aangevraagd, Goedgekeurd, Afgewezen, Ingetrokken
    `Aangevraagd`     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `IngevoerdDoor`   INT          NULL,                                  -- gevuld als een ander het invoerde
    `BeoordeeldDoor`  INT          NULL,
    `BeoordeeldOp`    DATETIME     NULL,
    `Reden`           VARCHAR(500) NOT NULL DEFAULT '',                   -- bij afwijzen of intrekken
    `LoketStatus`     VARCHAR(20)  NULL,                                  -- stap 2: doorgegeven aan de loonadministratie
    `LoketOp`         DATETIME     NULL,
    `LoketMelding`    VARCHAR(500) NULL,
    PRIMARY KEY (`VerlofID`),
    KEY `IX_Verlof_Werknemer` (`WerknemerID`, `Van`),
    KEY `IX_Verlof_Periode` (`Van`, `Tot`),
    KEY `IX_Verlof_Status` (`Status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Recht geven (voorbeeld; vul de juiste werknemer-id's in). Directie mag het altijd.
-- UPDATE `Werknemers` SET `MagVerlofGoedkeuren` = 1 WHERE `Werknemer-id` IN (0);
-- Wie het nu heeft:
-- SELECT `Werknemer-id`, `NaamVoluit` FROM `Werknemers` WHERE `MagVerlofGoedkeuren` <> 0;
