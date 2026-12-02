-- De stappen van de mechanische opbouw van de MPR-1, uitgeschreven door Sjoerd Quist (2-12-2026).
-- Ze komen onder de hoofdfase "Mechanisch opbouwen" van producttype MPR-1 (ProductNameID 31), in drie subfases
-- (in de lijst van Sjoerd begint de nummering drie keer opnieuw bij 10). Binnen elke subfase staat "op volgorde" aan:
-- de stappen worden van boven naar beneden afgewerkt.
--
-- LET OP, zelf nalopen voor het draaien:
-- - De namen van de drie subfases ('Base', 'Joint 1', 'Joint 2 en spindel') zijn een voorstel; in de lijst stonden ze
--   niet. Pas ze hier aan, of later in de app (Producten > MPR-1 > tab Opbouw).
-- - De proefstappen 'Test1' en 'test10' onder dezelfde fase blijven staan; haal ze in de app weg als ze niet meer nodig zijn.
-- - Alle stappen zijn verplicht. Een exemplaar dat nu in de fase Mechanisch opbouwen staat, moet ze dus afvinken voor
--   "Fase klaar"; exemplaren die deze fase al hebben afgerond merken er niets van.
--
-- Voegt alleen toe en mag vaker gedraaid worden: een subfase of stap die er al staat (zelfde naam, zelfde plek) wordt
-- overgeslagen. Bestaat de hoofdfase niet (meer), dan gebeurt er niets.

SET @fase = (SELECT `OpbouwStapID` FROM `ProductOpbouwStappen`
              WHERE `ProductNameID` = 31 AND `ParentStapID` IS NULL AND `Naam` = 'Mechanisch opbouwen' LIMIT 1);
SET @na = (SELECT COALESCE(MAX(`Volgorde`), 0) FROM `ProductOpbouwStappen` WHERE `ParentStapID` = @fase);

-- ---- de drie subfases ----
INSERT INTO `ProductOpbouwStappen` (`ProductNameID`, `ParentStapID`, `Volgorde`, `Soort`, `Naam`, `Verplicht`, `OpVolgorde`, `AddedAt`)
SELECT 31, @fase, @na + t.v, 'opbouw', t.n, 1, 1, NOW()
  FROM (SELECT 1 AS v, 'Base' AS n UNION ALL SELECT 2, 'Joint 1' UNION ALL SELECT 3, 'Joint 2 en spindel') t
 WHERE @fase IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM `ProductOpbouwStappen` x WHERE x.`ParentStapID` = @fase AND x.`Naam` = t.n);

SET @base   = (SELECT `OpbouwStapID` FROM `ProductOpbouwStappen` WHERE `ParentStapID` = @fase AND `Naam` = 'Base' LIMIT 1);
SET @joint1 = (SELECT `OpbouwStapID` FROM `ProductOpbouwStappen` WHERE `ParentStapID` = @fase AND `Naam` = 'Joint 1' LIMIT 1);
SET @joint2 = (SELECT `OpbouwStapID` FROM `ProductOpbouwStappen` WHERE `ParentStapID` = @fase AND `Naam` = 'Joint 2 en spindel' LIMIT 1);

-- ---- Base (stap 10-30) ----
INSERT INTO `ProductOpbouwStappen` (`ProductNameID`, `ParentStapID`, `Volgorde`, `Soort`, `Naam`, `Verplicht`, `OpVolgorde`, `AddedAt`)
SELECT 31, @base, t.v, 'opbouw', t.n, 1, 0, NOW()
  FROM (SELECT 1 AS v, 'Plaats de eRob motor voor joint 1' AS n
        UNION ALL SELECT 2, 'Bevestig de eRob motor voor joint 1'
        UNION ALL SELECT 3, 'Plaats de base op hulpstuk') t
 WHERE @base IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM `ProductOpbouwStappen` x WHERE x.`ParentStapID` = @base AND x.`Naam` = t.n);

-- ---- Joint 1 (stap 10-50) ----
INSERT INTO `ProductOpbouwStappen` (`ProductNameID`, `ParentStapID`, `Volgorde`, `Soort`, `Naam`, `Verplicht`, `OpVolgorde`, `AddedAt`)
SELECT 31, @joint1, t.v, 'opbouw', t.n, 1, 0, NOW()
  FROM (SELECT 1 AS v, 'Plaats de ronde 3D print voor de kabelgeleiding' AS n
        UNION ALL SELECT 2, 'Plaats Joint 1 op de base'
        UNION ALL SELECT 3, 'Bevestig Joint 1 op de base'
        UNION ALL SELECT 4, 'Bevestig 3D print voor de batterij PCB'
        UNION ALL SELECT 5, 'Monteer de eRob motor voor joint 2') t
 WHERE @joint1 IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM `ProductOpbouwStappen` x WHERE x.`ParentStapID` = @joint1 AND x.`Naam` = t.n);

-- ---- Joint 2 en spindel (stap 10-160) ----
INSERT INTO `ProductOpbouwStappen` (`ProductNameID`, `ParentStapID`, `Volgorde`, `Soort`, `Naam`, `Verplicht`, `OpVolgorde`, `AddedAt`)
SELECT 31, @joint2, t.v, 'opbouw', t.n, 1, 0, NOW()
  FROM (SELECT 1 AS v, 'Plaats en bevestig Joint 2 op Joint 1' AS n
        UNION ALL SELECT 2, 'Monteer de 3D print voor de kabelgeleiding'
        UNION ALL SELECT 3, 'Bereid de spindel voor'
        UNION ALL SELECT 4, 'Plaats de spindel'
        UNION ALL SELECT 5, 'Bevestig de spindel'
        UNION ALL SELECT 6, 'Plaats de Mosrac motor van Joint 4'
        UNION ALL SELECT 7, 'Sluit de Mosrac motor van Joint 4 op'
        UNION ALL SELECT 8, 'Werk de Mosrac motor van Joint 4 af'
        UNION ALL SELECT 9, 'Plaats de Mosrac motor van Joint 3'
        UNION ALL SELECT 10, 'Sluit de Mosrac motor van Joint 3 op'
        UNION ALL SELECT 11, 'Werk de Mosrac motor van Joint 3 af'
        UNION ALL SELECT 12, 'Monteer de encoder printplaat van Joint 3'
        UNION ALL SELECT 13, 'Monteer de encoder ring van Joint 3'
        UNION ALL SELECT 14, 'Monteer de encoder printplaat van Joint 4'
        UNION ALL SELECT 15, 'Monteer de encoder ring van Joint 4'
        UNION ALL SELECT 16, 'Monteer de eindstop boven en onder') t
 WHERE @joint2 IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM `ProductOpbouwStappen` x WHERE x.`ParentStapID` = @joint2 AND x.`Naam` = t.n);

-- Nakijken: de fase met wat eronder hangt
SELECT s.`OpbouwStapID`, s.`ParentStapID`, s.`Volgorde`, s.`Naam`
  FROM `ProductOpbouwStappen` s
 WHERE s.`ParentStapID` = @fase OR s.`ParentStapID` IN (@base, @joint1, @joint2)
 ORDER BY (s.`ParentStapID` <> @fase), s.`ParentStapID`, s.`Volgorde`;
