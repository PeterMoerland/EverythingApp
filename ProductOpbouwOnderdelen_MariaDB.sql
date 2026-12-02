-- Onderdelen, gereedschap en hulpstukken per stap van de opbouw (wens Peter 2-12-2026, stap 3 van de werkinstructie).
-- Bij het producttype sleep je de regels van de stuklijst (de samenstelling van het artikel dat bij het type hoort) naar
-- de stappen van de opbouwboom: Producten > producttype > tab Opbouw > knop "Onderdelen per stap".
--
-- Een regel met een stap = dit artikel wordt in die stap gebruikt (Soort onderdeel: verbruikt uit de stuklijst;
-- gereedschap en hulpstuk: nodig bij de stap, niet verbruikt). Een regel zonder stap (OpbouwStapID NULL) staat links in
-- het scherm: een onderdeel dat niet in de stuklijst staat maar wel verdeeld moet worden, of een stuk gereedschap of een
-- hulpstuk dat klaarstaat om naar een stap te slepen. De koppeling is op artikel; na een nieuwe import uit Inventor
-- rekent het scherm opnieuw wat er nog over is.
--
-- Voegt alleen toe; mag vaker gedraaid worden. Zonder deze tabel werkt de opbouw zoals voorheen.
-- Terugdraaien: DROP TABLE `ProductOpbouwOnderdelen`;

CREATE TABLE IF NOT EXISTS `ProductOpbouwOnderdelen` (
    `OpbouwOnderdeelID` INT           NOT NULL AUTO_INCREMENT,
    `ProductNameID`     INT           NOT NULL COMMENT 'het producttype',
    `OpbouwStapID`      INT           NULL COMMENT 'de stap; NULL = links in het scherm (nog niet in een stap)',
    `ArtikelID`         INT           NOT NULL,
    `Aantal`            DECIMAL(12,3) NOT NULL DEFAULT 1,
    `Soort`             VARCHAR(12)   NOT NULL DEFAULT 'onderdeel' COMMENT 'onderdeel | gereedschap | hulpstuk',
    `Volgorde`          INT           NOT NULL DEFAULT 0,
    `Opmerking`         VARCHAR(300)  NULL,
    `AddedBy`           INT           NULL,
    `AddedAt`           DATETIME      NULL,
    PRIMARY KEY (`OpbouwOnderdeelID`),
    KEY `ix_opbouwonderdeel_type` (`ProductNameID`, `OpbouwStapID`, `Volgorde`),
    KEY `ix_opbouwonderdeel_artikel` (`ArtikelID`),
    CONSTRAINT `fk_opbouwonderdeel_stap` FOREIGN KEY (`OpbouwStapID`) REFERENCES `ProductOpbouwStappen` (`OpbouwStapID`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
