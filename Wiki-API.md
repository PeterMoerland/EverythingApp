# Wiki API

Met deze API kan een programma buiten de browser de wiki van de MDE-app lezen en er artikelen aan toevoegen. Ze is
gemaakt voor Claude op een pc binnen het MDE-netwerk: "zet deze uitleg in de wiki onder Mechanica", "werk het artikel
over de kabelgoot bij", "wat staat er in de wiki over Sysmac".

Geef dit bestand aan Claude, samen met het adres van de app en je sleutel.

## Toegang

- **Adres:** het adres van de MDE-app, met `/api/wiki` erachter. Alleen bereikbaar binnen het MDE-netwerk.
- **Sleutel:** dezelfde persoonlijke sleutel als voor het Activity board, in de kop `X-Sleutel`. Je vindt hem in de app
  bij **Werknemers** ▸ je eigen naam ▸ tabblad **API-sleutel**. Heb je Claude daar al gekoppeld (omgevingsvariabelen
  `MDE_APP` en `MDE_SLEUTEL`), dan hoef je niets te doen.
- Alles wat met de sleutel gebeurt staat op jouw naam: jij staat als schrijver bij het artikel en bij de versie.
- Zonder geldige sleutel: `401`. Staat de API uit: `404`. Tijdens het aftellen naar een nieuwe versie van de app: `503`.

Proberen of het werkt (laat zien wie je volgens de sleutel bent, en alle adressen):

```powershell
Invoke-RestMethod "$env:MDE_APP/api/wiki" -Headers @{ "X-Sleutel" = $env:MDE_SLEUTEL }
```

## Adressen

| Wat | Aanroep |
| --- | --- |
| Uitleg, wie ben ik | `GET /api/wiki` |
| Alle ruimtes met hun pad | `GET /api/wiki/ruimtes` |
| Ruimte maken | `POST /api/wiki/ruimtes` |
| De artikelen van een ruimte (zonder tekst) | `GET /api/wiki/ruimtes/{id}` |
| Zoeken in titel, tekst, sectie en tags | `GET /api/wiki/zoek?q=kabelgoot` |
| Eén artikel met tekst en bijlagen | `GET /api/wiki/artikelen/{id}` |
| Artikel toevoegen | `POST /api/wiki/artikelen` |
| Artikel bijwerken | `PATCH /api/wiki/artikelen/{id}` |
| Bijlage of plaatje bij een artikel | `POST /api/wiki/artikelen/{id}/bijlagen?naam=bestand.png` |
| Een bijlage ophalen (het bestand) | `GET /api/wiki/bijlagen/{id}` |

## Artikel toevoegen

```powershell
$kop = @{ "X-Sleutel" = $env:MDE_SLEUTEL }
$body = @{
    ruimte    = "Mechanica / InventorTools"     # nummer, naam of pad van de ruimte
    titel     = "Koker: hoeken in verstek"
    sectie    = "Part"                          # het kopje waaronder het artikel in de ruimte staat (mag weg)
    tags      = @("InventorTools", "koker")     # mag ook één tekst met komma's zijn
    inhoud    = "# Koker`n`nZo werkt het ..."   # Markdown
    opmerking = "Eerste versie"                 # de regel in de historie (mag weg)
} | ConvertTo-Json
Invoke-RestMethod "$env:MDE_APP/api/wiki/artikelen" -Method Post -Headers $kop `
    -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
```

Stuur de inhoud altijd als UTF-8-bytes (zoals hierboven), anders weigert de API tekens als é.

Het antwoord (`201`) geeft het artikel met zijn nummer, versie en `link` (het adres in de app).

- `ruimte` is het nummer van de ruimte, de naam (als die maar één keer voorkomt) of het pad vanaf boven, met `/`
  ertussen. `GET /api/wiki/ruimtes` geeft alle paden.
- `project` (mag weg) is een projectnummer; het artikel staat dan ook bij dat project.
- Bestaat de titel al in dezelfde ruimte, dan krijg je `409` met het nummer van dat artikel. Werk dat bij met `PATCH`.
- Staat dezelfde titel in een andere ruimte, dan wordt het artikel gewoon gemaakt, met een `letOp`: `[[Titel]]` wijst
  naar het oudste artikel met die titel.
- De tekst is hoogstens 500.000 tekens en het hele verzoek hoogstens 1 MB.

## Artikel bijwerken

Alleen de velden die je meegeeft veranderen. Elke wijziging van titel, tekst, sectie, tags of project maakt een nieuwe
versie; alleen een andere ruimte verplaatst het artikel zonder nieuwe versie.

```powershell
$body = @{ inhoud = $nieuweTekst; versie = 3; opmerking = "Hoofdstuk over de buislaser erbij" } | ConvertTo-Json
Invoke-RestMethod "$env:MDE_APP/api/wiki/artikelen/42" -Method Patch -Headers $kop `
    -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
```

`versie` is het versienummer dat je gelezen hebt. Heeft iemand het artikel intussen opgeslagen, dan krijg je `409` en
verandert er niets: lees het artikel opnieuw en zet je wijziging erin. Zonder `versie` wordt de laatste stand
bijgewerkt; doe dat alleen als je het artikel net gelezen hebt.

`"project": null` haalt het project weg; `"tags": []` haalt de tags weg.

## Opmaak van de tekst

Markdown: kopjes, vet, cursief, lijsten, tabellen, `code`, codeblokken en links. HTML in de tekst wordt niet uitgevoerd.

- Verwijzen naar een ander artikel: `[[Titel]]` of `[[Titel|andere tekst]]`. Op nummer: `[tekst](wiki?artikel=12)`.
- Een plaatje of bijlage: voeg hem eerst toe (zie hieronder) en zet de `verwijzing` uit het antwoord in de tekst,
  bijvoorbeeld `![overzicht.png](wiki/bijlage/123)`.

## Bijlage of plaatje toevoegen

De inhoud van het verzoek is het bestand zelf; de naam staat in het adres. Hoogstens 25 MB.

```powershell
$r = Invoke-RestMethod "$env:MDE_APP/api/wiki/artikelen/42/bijlagen?naam=overzicht.png" -Method Post -Headers $kop `
    -ContentType "application/octet-stream" -InFile "C:\pad\overzicht.png"
$r.bijlage.verwijzing      # ![overzicht.png](wiki/bijlage/123)
```

De bijlage hangt dan aan het artikel. Om het plaatje in de tekst te tonen, zet je de verwijzing in de `inhoud` met een
`PATCH`.

## Ruimte maken

```powershell
$body = @{ naam = "InventorTools"; onder = "Mechanica"; icoon = "axis-3d"; omschrijving = "Hulp bij de knoppen" } | ConvertTo-Json
Invoke-RestMethod "$env:MDE_APP/api/wiki/ruimtes" -Method Post -Headers $kop `
    -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
```

Zonder `onder` komt de ruimte bovenaan. Bestaat de naam op die plek al, dan komt die ruimte terug met `bestond: true`;
een tweede poging maakt dus geen tweede ruimte.

## Wat niet kan

Een artikel inactief zetten of terughalen, een bijlage wissen, een oude versie terugzetten, en ruimtes hernoemen,
verplaatsen of wissen. Dat doe je in de app.

## Fouten

Elke fout is JSON met `fout` in gewone taal: `400` (het verzoek klopt niet), `401` (sleutel), `403` (werknemer uit
dienst), `404` (bestaat niet), `409` (titel bestaat al, of het artikel is intussen gewijzigd), `413` (te groot),
`503` (de app wordt bijgewerkt; `opnieuwNaSeconden` zegt hoe lang).
