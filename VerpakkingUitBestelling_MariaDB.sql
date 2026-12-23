-- ===========================================================================
--  Verpakking bij maakdelen terug naar 1 per VE (melding Peter 23-12-2026).
--
--  De knop "Toevoegen / Overnemen uit een bestelling" in Artikelen > Leveranciers zette tot 23-12-2026 het aantal van
--  die bestelling als verpakking (StuksPerVE = 36) met het hele orderbedrag als prijs per VE (PrijsPerVE = 2250). De
--  orderbatch rondt een aantal af op hele verpakkingen, dus 30 nodig werd 36 aangevraagd (51089 bij Pre-Part).
--
--  Dit script zet de 23 regels die zo ontstaan zijn (Pre-Part, JLCPCB, Jansen Tholen; ArtikelSupplierID uit de lijst
--  hieronder, gecontroleerd op 23-12-2026) op 1 per VE met de prijs per stuk: PrijsPerVE / StuksPerVE.
--  Niet meegenomen, want mogelijk een echte verpakking: oudere regels van Materialise (10), MDE Automation (150),
--  Schur (5) en montagesnoer 30577 (100 m).
--
--  Mag vaker draaien: een regel die al op 1 staat, wordt overgeslagen.
-- ===========================================================================

-- 1. Bekijken wat er verandert
SELECT s.`ArtikelSupplierID`, s.`ArtikelID`, s.`SupplierID`, s.`StuksPerVE`, s.`PrijsPerVE`,
       ROUND(s.`PrijsPerVE` / s.`StuksPerVE`, 4) AS `NieuwePrijsPerStuk`
  FROM `ArtikelSupplier` s
 WHERE s.`ArtikelSupplierID` IN (37576, 37647, 38011, 38013, 38014, 38015, 38016, 38017, 38018, 38019, 38020, 38021,
                                 38022, 38023, 38024, 38025, 38034, 38273, 38274, 38276, 38290, 38297, 38298)
   AND s.`StuksPerVE` > 1;

-- 2. Reservekopie van die regels
CREATE TABLE IF NOT EXISTS `ArtikelSupplier_voor_20261223` AS
SELECT * FROM `ArtikelSupplier`
 WHERE `ArtikelSupplierID` IN (37576, 37647, 38011, 38013, 38014, 38015, 38016, 38017, 38018, 38019, 38020, 38021,
                               38022, 38023, 38024, 38025, 38034, 38273, 38274, 38276, 38290, 38297, 38298);

-- 3. Aanpassen
UPDATE `ArtikelSupplier`
   SET `PrijsPerVE` = ROUND(`PrijsPerVE` / `StuksPerVE`, 4),
       `StuksPerVE` = 1
 WHERE `ArtikelSupplierID` IN (37576, 37647, 38011, 38013, 38014, 38015, 38016, 38017, 38018, 38019, 38020, 38021,
                               38022, 38023, 38024, 38025, 38034, 38273, 38274, 38276, 38290, 38297, 38298)
   AND `StuksPerVE` > 1;

-- Terugdraaien (alleen als het nodig is):
-- UPDATE `ArtikelSupplier` s JOIN `ArtikelSupplier_voor_20261223` o ON o.`ArtikelSupplierID` = s.`ArtikelSupplierID`
--    SET s.`StuksPerVE` = o.`StuksPerVE`, s.`PrijsPerVE` = o.`PrijsPerVE`;
