-- Controlepunten bij een stap van de opbouw (wens Peter 2-12-2026): een meting of controle die de monteur bij een
-- stap vastlegt (bv. aanhaalmoment 12 Nm, speling 0,05-0,15 mm, "kabel geborgd: ja"). Iets anders dan een attribuut van
-- het product: een controlepunt hoort bij de stap en heeft grenzen; de waarde per exemplaar staat in een eigen tabel.
--
-- Beheer: Producten > producttype > tab Opbouw > rechtermuisknop op een stap > Controlepunten.
-- Invullen: bij het exemplaar, onder de stap (tab Opbouw). Een verplicht controlepunt dat leeg is, of een waarde die
-- buiten de grenzen valt (of "nee"), houdt het afvinken van de stap tegen. Elke waarde komt ook in ProductHistorie.
--
-- Voegt alleen toe; mag vaker gedraaid worden. Zonder deze tabellen werkt de opbouw zoals voorheen (geen controlepunten).
-- Terugdraaien: DROP TABLE `ProductOpbouwControlewaarden`; DROP TABLE `ProductOpbouwControlepunten`;

CREATE TABLE IF NOT EXISTS `ProductOpbouwControlepunten` (
    `ControlepuntID` INT           NOT NULL AUTO_INCREMENT,
    `OpbouwStapID`   INT           NOT NULL COMMENT 'de stap waar dit bij hoort',
    `Volgorde`       INT           NOT NULL DEFAULT 0,
    `Naam`           VARCHAR(80)   NOT NULL,
    `Soort`          VARCHAR(10)   NOT NULL DEFAULT 'getal' COMMENT 'getal | janee | keuze | tekst',
    `Eenheid`        VARCHAR(20)   NULL,
    `Min`            DECIMAL(18,6) NULL COMMENT 'ondergrens (soort getal); leeg = geen',
    `Max`            DECIMAL(18,6) NULL COMMENT 'bovengrens (soort getal); leeg = geen',
    `Keuzes`         VARCHAR(300)  NULL COMMENT 'soort keuze: de mogelijkheden, gescheiden door ;',
    `Verplicht`      TINYINT       NOT NULL DEFAULT 1,
    `Toelichting`    VARCHAR(300)  NULL,
    PRIMARY KEY (`ControlepuntID`),
    KEY `ix_controlepunt_stap` (`OpbouwStapID`, `Volgorde`),
    CONSTRAINT `fk_controlepunt_stap` FOREIGN KEY (`OpbouwStapID`) REFERENCES `ProductOpbouwStappen` (`OpbouwStapID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS `ProductOpbouwControlewaarden` (
    `ProductID`      INT          NOT NULL COMMENT 'het exemplaar (Producten.ProductenID)',
    `ControlepuntID` INT          NOT NULL,
    `Waarde`         VARCHAR(100) NOT NULL,
    `Goed`           TINYINT      NULL COMMENT '1 = binnen de grenzen, 0 = erbuiten, NULL = niet te beoordelen',
    `Op`             DATETIME     NOT NULL,
    `DoorID`         INT          NULL COMMENT 'Werknemers.Werknemer-id',
    PRIMARY KEY (`ProductID`, `ControlepuntID`),
    CONSTRAINT `fk_controlewaarde_punt` FOREIGN KEY (`ControlepuntID`) REFERENCES `ProductOpbouwControlepunten` (`ControlepuntID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
