-- De stuklijst zoals hij was toen hij voor het laatst is vastgelegd, per producttype (wens Peter 3-12-2026, de tweede
-- vorm van stap 4 van de werkinstructie). Daarmee kan het scherm Onderdelen per stap (Producten > producttype > tab
-- Opbouw) zeggen wat er SINDSDIEN in de stuklijst veranderd is, bijvoorbeeld door een nieuwe import uit Inventor:
-- een onderdeel is nieuw, vervallen, of het aantal is gewijzigd. Zonder deze tabel ziet de app alleen wat nu niet klopt
-- tussen de stuklijst en de stappen, niet of dat nieuw is of gewoon nog niet gedaan.
--
-- Per producttype en artikel het aantal in het hele product (de aantallen van de samenstellingen erboven
-- vermenigvuldigd). De regel met ArtikelID 0 is de kop: hij staat er altijd als er een stand is vastgelegd, ook bij een
-- lege stuklijst. De app legt de stand de eerste keer vanzelf vast (bij het openen van het scherm) en daarna met de
-- knop "Gezien, vastleggen"; de oude regels van dat type worden dan vervangen.
--
-- Voegt alleen toe; mag vaker gedraaid worden. Zonder deze tabel werkt alles zoals voorheen.
-- Terugdraaien: DROP TABLE `ProductOpbouwStuklijstStand`;

CREATE TABLE IF NOT EXISTS `ProductOpbouwStuklijstStand` (
    `ProductNameID`  INT           NOT NULL COMMENT 'het producttype',
    `ArtikelID`      INT           NOT NULL COMMENT 'het artikel; 0 = de kop van de stand',
    `Aantal`         DECIMAL(14,3) NOT NULL DEFAULT 0 COMMENT 'aantal in het hele product',
    `VastgelegdOp`   DATETIME      NOT NULL,
    `VastgelegdDoor` INT           NULL,
    PRIMARY KEY (`ProductNameID`, `ArtikelID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
