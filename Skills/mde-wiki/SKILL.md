---
name: mde-wiki
description: De wiki van de MDE-app lezen en bijwerken via de API. Gebruik deze skill als de gebruiker vraagt iets in de MDE-wiki te zetten, op te zoeken of bij te werken - bijvoorbeeld "zet deze uitleg in de wiki onder Mechanica", "maak een wiki-artikel van dit document", "werk het artikel over de kabelgoot bij" of "wat staat er in de wiki over Sysmac".
---

# MDE-wiki

Je werkt met de wiki van de MDE-app via een kleine REST-API. De API is alleen bereikbaar binnen het MDE-netwerk. Alles
wat je doet staat op naam van de gebruiker van wie de sleutel is: hij staat als schrijver bij het artikel.

## Verbinding

- Adres van de app: omgevingsvariabele `MDE_APP`. De API staat op `$env:MDE_APP/api/wiki`.
- Sleutel: omgevingsvariabele `MDE_SLEUTEL`, mee te sturen in de kop `X-Sleutel` (dezelfde als voor het Activity board).
- Ontbreekt een van de twee, vraag de gebruiker dan om hem te zetten (MDE-app ▸ Werknemers ▸ je eigen naam ▸ tabblad
  "API-sleutel" ▸ Script voor PowerShell kopiëren). **Vraag nooit om de sleutel in de chat te typen, toon hem nooit en
  schrijf hem nooit in een bestand.**

Gebruik PowerShell. Begin een sessie zo:

```powershell
$kop = @{ "X-Sleutel" = $env:MDE_SLEUTEL }; $api = "$env:MDE_APP/api/wiki"
Invoke-RestMethod "$api" -Headers $kop | ConvertTo-Json -Depth 6
Invoke-RestMethod "$api/ruimtes" -Headers $kop | ConvertTo-Json -Depth 6
```

Het eerste antwoord zegt wie je bent en geeft de adressen en regels; het tweede alle ruimtes met hun pad. Lees ze één
keer per sessie; raad geen ruimte.

Stuur inhoud altijd als UTF-8-bytes, anders weigert de API tekens als é:

```powershell
$body = @{ ruimte = "Mechanica / InventorTools"; titel = "…"; inhoud = $tekst } | ConvertTo-Json -Depth 6
Invoke-RestMethod "$api/artikelen" -Method Post -Headers $kop `
    -ContentType "application/json; charset=utf-8" -Body ([Text.Encoding]::UTF8.GetBytes($body))
```

Een lange tekst lees je uit een bestand: `$tekst = Get-Content pad.md -Raw -Encoding UTF8`.

## Adressen

| Doel | Aanroep |
| --- | --- |
| Alle ruimtes met hun pad | `GET /ruimtes` |
| Ruimte maken | `POST /ruimtes` met `{ "naam": "…", "onder": "Mechanica", "icoon": "…", "omschrijving": "…" }` |
| Artikelen van een ruimte (zonder tekst) | `GET /ruimtes/{id}` |
| Zoeken | `GET /zoek?q=kabelgoot` |
| Eén artikel met tekst, versie en bijlagen | `GET /artikelen/{id}` |
| Artikel toevoegen | `POST /artikelen` met `{ "ruimte", "titel", "inhoud", "sectie"?, "tags"?, "project"?, "opmerking"? }` |
| Artikel bijwerken (alleen wat je meegeeft) | `PATCH /artikelen/{id}` met `{ "inhoud"?, "titel"?, "sectie"?, "tags"?, "ruimte"?, "project"?, "opmerking"?, "versie"? }` |
| Bijlage of plaatje erbij | `POST /artikelen/{id}/bijlagen?naam=bestand.png` met het bestand als inhoud (`-InFile`, `-ContentType application/octet-stream`) |
| Een bijlage ophalen | `GET /bijlagen/{id}` |

## Werkwijze

1. **Zoek eerst** (`/zoek`, of de lijst van de ruimte) of er al een artikel over het onderwerp is. Bestaat het, werk het
   dan bij in plaats van een tweede te maken. `POST /artikelen` met een titel die in dezelfde ruimte al bestaat geeft
   `409` met het nummer van het bestaande artikel.
2. **Kies de ruimte met de gebruiker** als die niet genoemd is; noem het pad dat je wilt gebruiken. Maak alleen een
   nieuwe ruimte als de gebruiker dat wil.
3. **Bijwerken:** lees het artikel (`GET /artikelen/{id}`), pas de tekst aan en stuur bij de `PATCH` de `versie` mee
   die je gelezen hebt. Bij `409` heeft een ander het artikel intussen opgeslagen: lees opnieuw, zet je wijziging erin
   en overleg met de gebruiker als de wijziging van de ander jouw stuk raakt. Overschrijf nooit blind.
4. Geef een korte `opmerking` mee: die staat in de historie van het artikel.
5. Noem na afloop de `link` uit het antwoord, zodat de gebruiker het artikel kan openen.

## De tekst

- Markdown: kopjes, vet, lijsten, tabellen, `code`, codeblokken, links. HTML wordt niet uitgevoerd.
- Begin de tekst niet met de titel als kop: de titel staat al boven het artikel.
- Verwijzen naar een ander artikel: `[[Titel]]` of `[[Titel|andere tekst]]`; op nummer `[tekst](wiki?artikel=12)`.
  Gebruik het nummer als dezelfde titel in meer ruimtes voorkomt.
- Plaatje: eerst toevoegen als bijlage, dan de `verwijzing` uit het antwoord (bv. `![naam.png](wiki/bijlage/123)`) in
  de tekst zetten met een `PATCH`.
- `sectie` is het kopje waaronder het artikel in de lijst van de ruimte staat; kijk welke secties de ruimte al heeft.
- `tags`: een lijst of één tekst met komma's.

## Wat niet kan

Een artikel inactief zetten of terughalen, een bijlage wissen, een oude versie terugzetten, en ruimtes hernoemen,
verplaatsen of wissen. Zeg dat de gebruiker dat in de app doet.

## Fouten

Elke fout is JSON met `fout` in gewone taal; geef die door. `503` met `onderhoud: true` = de app wordt bijgewerkt:
wacht `opnieuwNaSeconden` en probeer het opnieuw; er is dan niets gewijzigd.
