using System.Text.Json;

namespace EverythingApp.Services;

/// <summary>
/// API voor de wiki (wens gebruiker 18-12-2026: "een API zodat wiki's toegevoegd kunnen worden"): een programma buiten
/// de browser, in de praktijk Claude op een pc binnen het MDE-netwerk, kan ruimtes en artikelen lezen, artikelen
/// toevoegen en bijwerken en er een bijlage of plaatje bij zetten. De afspraken voor de gebruiker staan in Wiki-API.md.
///
/// - Dezelfde persoonlijke sleutel als de Activity board API (kop <c>X-Sleutel</c>, config <c>ActivityBoardApi:Sleutels</c>,
///   <see cref="ActivityBoardApi.SleutelpoortAsync"/>): wie Claude al gekoppeld heeft, hoeft niets te doen. Alles staat
///   op naam van de werknemer van de sleutel (GewijzigdDoor, de versie, de bijlage in de filestore).
/// - Dezelfde laag als het scherm (<see cref="Wiki"/>): elke keer opslaan is een versie, en wie een verouderde versie
///   meestuurt krijgt 409 in plaats van dat hij het werk van een ander overschrijft.
/// - Bewust niet: een artikel inactief zetten, een bijlage wissen, een oude versie terugzetten, en ruimtes hernoemen,
///   verplaatsen of wissen. Dat doe je in de app.
/// </summary>
public static class WikiBuitenApi
{
    private const int MaxZoek = 100;
    private const StringComparison Los = StringComparison.OrdinalIgnoreCase;
    private static readonly char[] Padscheiders = { '/', '>', '▸', '\\' };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private static IResult Goed(object inhoud, int code = 200) => Results.Json(inhoud, Json, statusCode: code);
    private static IResult Fout(int code, string tekst) => Results.Json(new { fout = tekst }, Json, statusCode: code);
    private static bool Heeft(JsonElement o, string naam, out JsonElement waarde) => ActivityBoardApi.Heeft(o, naam, out waarde);
    /// <summary>Zie Route in <see cref="ActivityBoardApi"/>: zonder dit gooit MapGet het antwoord weg.</summary>
    private static Delegate Route(Func<HttpContext, Task<IResult>> werk) => werk;

    /// <summary>Alles van één verzoek: wie het doet, de wiki en de ruimtes (één keer gelezen).</summary>
    private sealed class Verzoek
    {
        public required HttpContext Http { get; init; }
        public required Wiki Wiki { get; init; }
        public required int WieId { get; init; }
        public required string WieNaam { get; init; }
        public required List<WikiRuimte> Ruimtes { get; init; }

        public string Basis => $"{Http.Request.Scheme}://{Http.Request.Host}{Http.Request.PathBase}";
        public string Link(int artikelId) => $"{Basis}/{Wiki.ArtikelAdres}{artikelId}";
        public string Pad(int? ruimteId)
        {
            var delen = new List<string>();
            for (var r = Ruimtes.FirstOrDefault(x => x.Id == ruimteId); r is not null && delen.Count < 20; r = Ruimtes.FirstOrDefault(x => x.Id == r.OuderId))
                delen.Insert(0, r.Naam);
            return string.Join(" / ", delen);
        }
        public void Log(string wat)
            => Http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("WikiApi").LogInformation("Wiki API, {Wie} ({Id}): {Wat}", WieNaam, WieId, wat);
    }

    /// <summary>Controleert de sleutel en voert het werk uit; een fout in de app wordt een nette 500 zonder details.</summary>
    private static async Task<IResult> Met(HttpContext ctx, Func<Verzoek, Task<IResult>> werk)
    {
        var wiki = ctx.RequestServices.GetRequiredService<Wiki>();
        if (!wiki.Beschikbaar) return Results.NotFound();
        var (werknemer, weigering) = await ActivityBoardApi.SleutelpoortAsync(ctx);
        if (weigering is not null) return weigering;
        try
        {
            if (!await wiki.AanwezigAsync()) return Fout(503, "De wiki is in deze app nog niet ingericht.");
            // dezelfde personenlijst als het Activity board: bestaat de werknemer van de sleutel nog, en hoe heet hij?
            var personen = await ctx.RequestServices.GetRequiredService<IActivityBoardRepository>().GetPersonenAsync();
            if (personen.FirstOrDefault(p => p.Id == werknemer) is not { Kiesbaar: true } ik)
                return Fout(403, "De werknemer van deze sleutel bestaat niet of is uit dienst.");
            return await werk(new Verzoek { Http = ctx, Wiki = wiki, WieId = ik.Id, WieNaam = ik.Naam, Ruimtes = await wiki.RuimtesAsync() });
        }
        catch (WikiConflictException ex) { return Fout(409, ex.Message); }
        catch (InvalidOperationException ex) { return Fout(400, ex.Message); }       // de meldingen van Wiki zelf (titel leeg, naam bestaat al …)
        catch (Exception ex)
        {
            ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("WikiApi")
               .LogError(ex, "Wiki API: {Methode} {Pad} mislukt", ctx.Request.Method, ctx.Request.Path);
            return Fout(500, "Er ging iets mis in de app. De oorzaak staat in het logboek van de app.");
        }
    }

    // ------------------------------------------------------------------ uitleg en skill als download

    /// <summary>Wiki-API.md en de skill voor Claude (zip), voor de links bij "mijn sleutel" op de pagina Werknemers.</summary>
    public static RouteHandlerBuilder[] MapWikiApiUitleg(this WebApplication app)
    {
        static string? Vind(IWebHostEnvironment env, string rel)
            => new[] { Path.Combine(AppContext.BaseDirectory, rel), Path.Combine(env.ContentRootPath, rel) }.FirstOrDefault(File.Exists);

        var uitleg = app.MapGet("/tools/wiki-api/uitleg", (IWebHostEnvironment env) =>
            Vind(env, "Wiki-API.md") is { } pad
                ? Results.File(File.ReadAllBytes(pad), "text/markdown; charset=utf-8", "Wiki-API.md")
                : Results.NotFound());

        var skill = app.MapGet("/tools/wiki-api/skill", (IWebHostEnvironment env) =>
        {
            if (Vind(env, Path.Combine("Skills", "mde-wiki", "SKILL.md")) is not { } pad) return Results.NotFound();
            using var ms = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
            {
                using var s = zip.CreateEntry("mde-wiki/SKILL.md").Open();
                var inhoud = File.ReadAllBytes(pad);
                s.Write(inhoud, 0, inhoud.Length);
            }
            return Results.File(ms.ToArray(), "application/zip", "mde-wiki.zip");
        });
        return new[] { uitleg, skill };
    }

    // ------------------------------------------------------------------ adressen

    public static void MapWikiApi(this WebApplication app)
    {
        var api = app.MapGroup("/api/wiki");

        api.MapGet("/", Route(ctx => Met(ctx, v => Task.FromResult(Goed(new
        {
            ik = new { id = v.WieId, naam = v.WieNaam },
            adressen = new[]
            {
                "GET   /api/wiki/ruimtes                          (alle ruimtes met hun pad, bv. Mechanica / InventorTools)",
                "POST  /api/wiki/ruimtes                          { naam, onder?, icoon?, omschrijving? }  (onder: nummer, naam of pad van de ruimte erboven)",
                "GET   /api/wiki/ruimtes/{id}                     (de artikelen van een ruimte, zonder tekst; ?inactief=true ook de inactieve)",
                "GET   /api/wiki/zoek?q=tekst                     (in titel, tekst, sectie en tags)",
                "GET   /api/wiki/artikelen/{id}                   (met de tekst, de versie en de bijlagen)",
                "POST  /api/wiki/artikelen                        { ruimte, titel, inhoud, sectie?, tags?, project?, opmerking? }",
                "PATCH /api/wiki/artikelen/{id}                   { titel?, inhoud?, sectie?, tags?, ruimte?, project?, opmerking?, versie? }  (alleen wat je meegeeft verandert)",
                "POST  /api/wiki/artikelen/{id}/bijlagen?naam=bestand.png   (de inhoud is het bestand zelf, hoogstens 25 MB)",
                "GET   /api/wiki/bijlagen/{id}                    (het bestand zelf)",
            },
            ruimte = "ruimte is het nummer van de ruimte, de naam (als die maar één keer voorkomt) of het pad vanaf boven, bv. \"Mechanica / InventorTools\".",
            inhoud = "De tekst is Markdown (kopjes, vet, lijsten, tabellen, `code`, codeblokken, links). Verwijzen naar een ander artikel: " +
                     "[[Titel]] of [[Titel|andere tekst]]; op nummer: [tekst](wiki?artikel=12). Een bijlage of plaatje zet je in de tekst met de " +
                     "verwijzing die je bij het toevoegen terugkrijgt, bv. ![naam.png](wiki/bijlage/123). HTML in de tekst wordt niet uitgevoerd.",
            versies = "Elke keer opslaan maakt een versie; opmerking is de regel die erbij in de historie staat. Stuur bij PATCH de versie mee die je " +
                      "gelezen hebt: heeft iemand het artikel intussen opgeslagen, dan krijg je 409 en verandert er niets. Zonder versie wordt de " +
                      "laatste stand bijgewerkt.",
            dubbel = "POST /artikelen met een titel die in dezelfde ruimte al bestaat geeft 409 met het nummer van dat artikel; werk dat bij met PATCH.",
            nietMogelijk = "Een artikel inactief zetten of terughalen, een bijlage wissen, een oude versie terugzetten, en ruimtes hernoemen, verplaatsen of wissen: dat doe je in de app.",
        })))));

        api.MapGet("/ruimtes", Route(ctx => Met(ctx, v => Task.FromResult(Goed(new
        {
            ruimtes = v.Ruimtes.Select(r => RuimteUit(r, v)).OrderBy(r => r.pad, StringComparer.OrdinalIgnoreCase),
        })))));

        // Ruimte maken. Bestaat de naam op die plek al, dan komt die terug met bestond = true.
        api.MapPost("/ruimtes", Route(ctx => Met(ctx, async v =>
        {
            if (await ActivityBoardApi.Body(ctx) is not { ValueKind: JsonValueKind.Object } json)
                return Fout(400, "Verwacht een JSON-object in UTF-8: { \"naam\": \"…\", \"onder\": \"Mechanica\" }.");
            if (Onbekend(json, "naam", "onder", "icoon", "omschrijving") is { } fout) return Fout(400, fout);
            var naam = Tekst(json, "naam").ReplaceLineEndings(" ");
            if (naam.Length == 0) return Fout(400, "naam ontbreekt.");
            int? ouder = null;
            if (Heeft(json, "onder", out var o) && o.ValueKind != JsonValueKind.Null)
            {
                var (ruimte, waarom) = ZoekRuimte(v, o);
                if (ruimte is null) return Fout(400, "onder: " + waarom);
                ouder = ruimte.Id;
            }
            if (v.Ruimtes.FirstOrDefault(r => r.OuderId == ouder && r.Naam.Equals(naam, Los)) is { } er)
                return Goed(new { bestond = true, ruimte = RuimteUit(er, v) });
            var id = await v.Wiki.BewaarRuimteAsync(0, ouder, naam, Tekst(json, "icoon"), Tekst(json, "omschrijving"));
            v.Log($"ruimte {id} gemaakt");
            var nieuw = (await v.Wiki.RuimtesAsync()).FirstOrDefault(r => r.Id == id);
            if (nieuw is null) return Fout(500, "De ruimte is gemaakt maar kon niet worden gelezen.");
            v.Ruimtes.Add(nieuw);
            return Goed(new { bestond = false, ruimte = RuimteUit(nieuw, v) }, 201);
        })));

        api.MapGet("/ruimtes/{id:int}", (HttpContext ctx, int id, bool? inactief) => Met(ctx, async v =>
        {
            if (v.Ruimtes.FirstOrDefault(r => r.Id == id) is not { } ruimte) return Fout(404, $"Ruimte {id} bestaat niet.");
            var lijst = await v.Wiki.ArtikelenAsync(id, inactief == true);
            return Goed(new
            {
                ruimte = RuimteUit(ruimte, v),
                subruimtes = v.Ruimtes.Where(r => r.OuderId == id).Select(r => RuimteUit(r, v)),
                artikelen = lijst.Select(a => Kort(a, v)),
            });
        }));

        api.MapGet("/zoek", (HttpContext ctx, string? q) => Met(ctx, async v =>
        {
            q = (q ?? "").Trim();
            if (q.Length < 2) return Fout(400, "Geef een zoektekst van minstens twee tekens: ?q=tekst.");
            if (q.Length > MaxZoek) return Fout(400, $"De zoektekst is langer dan {MaxZoek} tekens.");
            var treffers = await v.Wiki.ZoekAsync(q);
            return Goed(new { treffers = treffers.Select(t => new { artikel = Kort(t.Artikel, v), fragment = t.Fragment }) });
        }));

        api.MapGet("/artikelen/{id:int}", (HttpContext ctx, int id) => Met(ctx, async v =>
            await v.Wiki.ArtikelAsync(id) is { } a ? Goed(new { artikel = await Vol(a, v) }) : Fout(404, $"Artikel {id} bestaat niet.")));

        api.MapPost("/artikelen", Route(ctx => Met(ctx, async v =>
        {
            if (await ActivityBoardApi.Body(ctx) is not { ValueKind: JsonValueKind.Object } json)
                return Fout(400, "Verwacht een JSON-object in UTF-8 (hoogstens 1 MB): { \"ruimte\": \"Mechanica\", \"titel\": \"…\", \"inhoud\": \"…\" }.");
            if (Onbekend(json, "ruimte", "titel", "inhoud", "sectie", "tags", "project", "opmerking") is { } fout) return Fout(400, fout);
            if (!Heeft(json, "ruimte", out var r) || r.ValueKind == JsonValueKind.Null)
                return Fout(400, "ruimte ontbreekt: het nummer, de naam of het pad van de ruimte (GET /api/wiki/ruimtes).");
            var (ruimte, waarom) = ZoekRuimte(v, r);
            if (ruimte is null) return Fout(400, "ruimte: " + waarom);
            var titel = Tekst(json, "titel").ReplaceLineEndings(" ");
            if (titel.Length == 0) return Fout(400, "titel ontbreekt.");
            if (Heeft(json, "inhoud", out var i) && i.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return Fout(400, "inhoud is een tekst (Markdown).");
            if (LeesTags(json) is not { } tags) return Fout(400, "tags is een tekst met komma's of een lijst van teksten.");
            var (project, projectTekst, projectFout) = await LeesProject(json, v);
            if (projectFout is not null) return Fout(400, projectFout);

            // dezelfde titel in dezelfde ruimte: geen tweede artikel, maar het nummer van het bestaande
            var bestaand = (await v.Wiki.ArtikelenAsync(ruimte.Id, ookInactief: true)).FirstOrDefault(a => a.Titel.Equals(titel, Los));
            if (bestaand is not null)
                return Results.Json(new
                {
                    fout = $"In {v.Pad(ruimte.Id)} staat al een artikel met de titel '{bestaand.Titel}'{(bestaand.Actief ? "" : " (inactief; terughalen kan in de app)")}. " +
                           $"Werk het bij met PATCH /api/wiki/artikelen/{bestaand.Id}, of kies een andere titel.",
                    artikel = Kort(bestaand, v),
                }, Json, statusCode: 409);
            var elders = (await v.Wiki.TitelsAsync()).TryGetValue(titel, out var ander) ? ander : (int?)null;

            var id = await v.Wiki.BewaarAsync(new WikiArtikel
            {
                RuimteId = ruimte.Id, Titel = titel, Sectie = Tekst(json, "sectie").ReplaceLineEndings(" "), Tags = tags,
                Inhoud = i.ValueKind == JsonValueKind.String ? i.GetString()! : "",
                ProjectId = project, ProjectTekst = projectTekst,
            }, Opmerking(json, "Aangemaakt via de API"), v.WieId);
            v.Log($"artikel {id} aangemaakt in ruimte {ruimte.Id}");
            var nieuw = await v.Wiki.ArtikelAsync(id);
            if (nieuw is null) return Fout(500, "Het artikel is opgeslagen maar kon niet worden gelezen.");
            return Goed(new
            {
                artikel = Kort(nieuw, v),
                letOp = elders is int e
                    ? $"Er is al een artikel met deze titel in een andere ruimte (nummer {e}); [[{titel}]] wijst naar dat oudste artikel. Verwijs naar dit artikel op nummer: [tekst](wiki?artikel={id})."
                    : null,
            }, 201);
        })));

        api.MapMethods("/artikelen/{id:int}", new[] { "PATCH" }, (HttpContext ctx, int id) => Met(ctx, async v =>
        {
            if (await ActivityBoardApi.Body(ctx) is not { ValueKind: JsonValueKind.Object } json)
                return Fout(400, "Verwacht een JSON-object in UTF-8 (hoogstens 1 MB) met de velden die moeten veranderen.");
            if (Onbekend(json, "ruimte", "titel", "inhoud", "sectie", "tags", "project", "opmerking", "versie") is { } fout) return Fout(400, fout);
            if (await v.Wiki.ArtikelAsync(id) is not { } a) return Fout(404, $"Artikel {id} bestaat niet.");
            if (!a.Actief) return Fout(400, "Dit artikel is inactief; haal het eerst terug in de app.");
            if (Heeft(json, "versie", out var ver) && ver.ValueKind != JsonValueKind.Null)
            {
                if (ver.ValueKind != JsonValueKind.Number || !ver.TryGetInt32(out var gelezen)) return Fout(400, "versie is het versienummer dat je gelezen hebt.");
                if (gelezen != a.Versie)
                    return Fout(409, $"Het artikel staat nu op versie {a.Versie} (opgeslagen door {(a.GewijzigdDoor.Length > 0 ? a.GewijzigdDoor : "iemand")} op {a.GewijzigdOp:d-M-yyyy HH:mm}); " +
                                     $"jij las versie {gelezen}. Lees het opnieuw en zet je wijziging erin. Er is niets veranderd.");
            }

            var ruimteId = a.RuimteId;
            if (Heeft(json, "ruimte", out var r) && r.ValueKind != JsonValueKind.Null)
            {
                var (ruimte, waarom) = ZoekRuimte(v, r);
                if (ruimte is null) return Fout(400, "ruimte: " + waarom);
                ruimteId = ruimte.Id;
            }
            var anders = false;
            if (Heeft(json, "titel", out _))
            {
                var titel = Tekst(json, "titel").ReplaceLineEndings(" ");
                if (titel.Length == 0) return Fout(400, "titel mag niet leeg zijn.");
                if (titel != a.Titel) { a.Titel = titel; anders = true; }
            }
            if ((ruimteId != a.RuimteId || anders)
                && (await v.Wiki.ArtikelenAsync(ruimteId, ookInactief: true)).FirstOrDefault(x => x.Id != id && x.Titel.Equals(a.Titel, Los)) is { } dubbel)
                return Fout(409, $"In {v.Pad(ruimteId)} staat al een artikel met de titel '{dubbel.Titel}' (nummer {dubbel.Id}). Er is niets veranderd.");
            if (Heeft(json, "inhoud", out var i))
            {
                if (i.ValueKind != JsonValueKind.String) return Fout(400, "inhoud is een tekst (Markdown).");
                if (i.GetString() != a.Inhoud) { a.Inhoud = i.GetString()!; anders = true; }
            }
            if (Heeft(json, "sectie", out _))
            {
                var sectie = Tekst(json, "sectie").ReplaceLineEndings(" ");
                if (sectie != a.Sectie) { a.Sectie = sectie; anders = true; }
            }
            if (Heeft(json, "tags", out _))
            {
                if (LeesTags(json) is not { } tags) return Fout(400, "tags is een tekst met komma's of een lijst van teksten.");
                if (tags != Wiki.NetteTags(a.Tags)) { a.Tags = tags; anders = true; }
            }
            if (Heeft(json, "project", out _))
            {
                var (project, projectTekst, projectFout) = await LeesProject(json, v);
                if (projectFout is not null) return Fout(400, projectFout);
                if (project != a.ProjectId) { a.ProjectId = project; a.ProjectTekst = projectTekst; anders = true; }
            }

            var verplaatst = ruimteId != a.RuimteId;
            if (anders)
            {
                a.RuimteId = ruimteId;
                await v.Wiki.BewaarAsync(a, Opmerking(json, "Bijgewerkt via de API"), v.WieId);
            }
            else if (verplaatst) await v.Wiki.VerplaatsAsync(id, ruimteId);       // zoals slepen op het scherm: geen nieuwe versie
            if (anders || verplaatst) v.Log($"artikel {id} {(anders ? "bijgewerkt" : "verplaatst")}");
            var nu = await v.Wiki.ArtikelAsync(id);
            if (nu is null) return Fout(500, "Het artikel is opgeslagen maar kon niet worden gelezen.");
            return Goed(new { gewijzigd = anders || verplaatst, nieuweVersie = anders, artikel = Kort(nu, v) });
        }));

        // Een bijlage of plaatje erbij: de inhoud van het verzoek is het bestand zelf, de naam staat in het adres.
        api.MapPost("/artikelen/{id:int}/bijlagen", (HttpContext ctx, int id, string? naam) => Met(ctx, async v =>
        {
            naam = Path.GetFileName((naam ?? "").Trim());
            if (naam.Length == 0 || naam.Length > 150 || Path.GetExtension(naam).Length < 2)
                return Fout(400, "Geef de bestandsnaam met extensie in het adres: ?naam=overzicht.png (hoogstens 150 tekens).");
            if (await v.Wiki.ArtikelAsync(id) is not { } a) return Fout(404, $"Artikel {id} bestaat niet.");
            if (!a.Actief) return Fout(400, "Dit artikel is inactief; haal het eerst terug in de app.");
            if (ctx.Request.ContentLength > Wiki.MaxBijlage) return Fout(413, "Het bestand is groter dan 25 MB.");
            using var ms = new MemoryStream();
            var buf = new byte[81920];
            int n;
            while ((n = await ctx.Request.Body.ReadAsync(buf)) > 0)
            {
                if (ms.Length + n > Wiki.MaxBijlage) return Fout(413, "Het bestand is groter dan 25 MB.");
                ms.Write(buf, 0, n);
            }
            if (ms.Length == 0) return Fout(400, "Het bestand is leeg. Stuur de inhoud van het bestand als inhoud van het verzoek (in PowerShell: -InFile).");
            var b = await v.Wiki.BijlageToevoegenAsync(id, naam, ms.ToArray(), v.WieId);
            v.Log($"bijlage {b.FileStoreId} bij artikel {id}");
            return Goed(new { bijlage = BijlageUit(b, v), tip = "Zet de verwijzing in de tekst van het artikel (PATCH met inhoud) om het plaatje of de link te tonen." }, 201);
        }));

        api.MapGet("/bijlagen/{id:int}", (HttpContext ctx, int id) => Met(ctx, async v =>
        {
            if (await v.Wiki.BijlageAsync(id) is not { } b) return Fout(404, $"Bijlage {id} bestaat niet.");
            if (b.Inhoud is null && !File.Exists(b.Pad)) return Fout(404, $"Het bestand van bijlage {id} staat niet meer in de filestore.");
            var mime = FilestoreService.MimeVoor(b.Naam);
            return b.Inhoud is not null ? Results.File(b.Inhoud, mime, b.Naam) : Results.File(b.Pad!, mime, b.Naam);
        }));
    }

    // ------------------------------------------------------------------ uitvoer

    private sealed record RuimteJson(int id, string naam, string pad, string? icoon, string? omschrijving, int? onder, int artikelen);

    private static RuimteJson RuimteUit(WikiRuimte r, Verzoek v)
        => new(r.Id, r.Naam, v.Pad(r.Id), r.Icoon.Length > 0 ? r.Icoon : null, r.Omschrijving.Length > 0 ? r.Omschrijving : null, r.OuderId, r.Aantal);

    private sealed record ArtikelJson(int id, string titel, int ruimte, string pad, string? sectie, List<string>? tags, int versie, bool? actief,
                                      string? project, string? gewijzigdDoor, string gewijzigdOp, string link)
    {
        public string? inhoud { get; init; }
        public List<object>? bijlagen { get; init; }
    }

    private static ArtikelJson Kort(WikiArtikel a, Verzoek v)
    {
        var tags = a.TagLijst.ToList();
        return new(a.Id, a.Titel, a.RuimteId, v.Pad(a.RuimteId), a.Sectie.Length > 0 ? a.Sectie : null, tags.Count > 0 ? tags : null, a.Versie,
                   a.Actief ? null : false, a.ProjectId is null ? null : a.ProjectTekst, a.GewijzigdDoor.Length > 0 ? a.GewijzigdDoor : null,
                   a.GewijzigdOp.ToString("yyyy-MM-dd HH:mm"), v.Link(a.Id));
    }

    private static async Task<ArtikelJson> Vol(WikiArtikel a, Verzoek v)
    {
        var bijlagen = (await v.Wiki.BijlagenAsync(a.Id)).Select(b => BijlageUit(b, v)).ToList();
        return Kort(a, v) with { inhoud = a.Inhoud, bijlagen = bijlagen.Count > 0 ? bijlagen : null };
    }

    private static object BijlageUit(WikiBijlage b, Verzoek v) => new
    {
        id = b.FileStoreId, naam = b.Naam, afbeelding = b.IsAfbeelding, verwijzing = b.Verwijzing, adres = $"{v.Basis}/api/wiki/bijlagen/{b.FileStoreId}",
    };

    // ------------------------------------------------------------------ invoer

    private static string? Onbekend(JsonElement json, params string[] bekend)
    {
        foreach (var p in json.EnumerateObject())
            if (!bekend.Contains(p.Name, StringComparer.OrdinalIgnoreCase)) return $"Onbekend veld '{p.Name}'. Bekende velden: {string.Join(", ", bekend)}.";
        return null;
    }

    private static string Tekst(JsonElement json, string veld)
        => Heeft(json, veld, out var w) && w.ValueKind == JsonValueKind.String ? w.GetString()!.Trim() : "";

    private static string Opmerking(JsonElement json, string standaard)
        => Tekst(json, "opmerking").ReplaceLineEndings(" ") is { Length: > 0 } eigen ? eigen : standaard;

    /// <summary>Tags als tekst met komma's of als lijst; null = geen van beide. Zonder het veld: leeg.</summary>
    private static string? LeesTags(JsonElement json)
    {
        if (!Heeft(json, "tags", out var t) || t.ValueKind == JsonValueKind.Null) return "";
        if (t.ValueKind == JsonValueKind.String) return Wiki.NetteTags(t.GetString());
        if (t.ValueKind != JsonValueKind.Array || t.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String)) return null;
        return Wiki.NetteTags(string.Join(",", t.EnumerateArray().Select(x => x.GetString()!.Replace(',', ' '))));
    }

    /// <summary>Het veld project: een projectnummer; null of weglaten = geen project.</summary>
    private static async Task<(int? Id, string Tekst, string? Fout)> LeesProject(JsonElement json, Verzoek v)
    {
        if (!Heeft(json, "project", out var p) || p.ValueKind == JsonValueKind.Null) return (null, "", null);
        var tekst = p.ValueKind == JsonValueKind.Number ? p.ToString() : p.ValueKind == JsonValueKind.String ? p.GetString()!.Trim() : "";
        if (!int.TryParse(tekst, out var nr)) return (null, "", "project: geef het projectnummer, bv. 226102; null haalt het project weg.");
        var project = (await v.Http.RequestServices.GetRequiredService<IProjectRepository>().ZoekProjectenAsync(null, tekst, null, 0, 40)).FirstOrDefault(x => x.Nummer == nr);
        return project is null ? (null, "", $"Project {nr} is niet gevonden.") : (project.Id, $"{project.Nummer} {project.Omschrijving}".Trim(), null);
    }

    /// <summary>
    /// Een ruimte op nummer, op naam (als die maar één keer voorkomt) of op pad vanaf boven ("Mechanica / InventorTools").
    /// Niet gevonden of niet eenduidig: de reden, met de paden om uit te kiezen.
    /// </summary>
    private static (WikiRuimte? Ruimte, string Waarom) ZoekRuimte(Verzoek v, JsonElement waarde)
    {
        if (waarde.ValueKind == JsonValueKind.Number && waarde.TryGetInt32(out var id))
            return v.Ruimtes.FirstOrDefault(r => r.Id == id) is { } opId ? (opId, "") : (null, $"ruimte {id} bestaat niet. Zie GET /api/wiki/ruimtes.");
        var tekst = waarde.ValueKind == JsonValueKind.String ? waarde.GetString()!.Trim() : "";
        if (tekst.Length == 0) return (null, "geef het nummer, de naam of het pad van de ruimte.");
        if (int.TryParse(tekst, out var alsNummer) && v.Ruimtes.FirstOrDefault(r => r.Id == alsNummer) is { } metNummer) return (metNummer, "");

        var delen = tekst.Split(Padscheiders, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (delen.Length > 1)
        {
            WikiRuimte? hier = null;
            foreach (var deel in delen)
            {
                var ouder = hier?.Id;
                hier = v.Ruimtes.FirstOrDefault(r => r.OuderId == ouder && r.Naam.Equals(deel, Los));
                if (hier is null) break;
            }
            if (hier is not null) return (hier, "");
        }
        // de hele tekst als naam: een naam mag zelf een schuine streep hebben
        var opNaam = v.Ruimtes.Where(r => r.Naam.Equals(tekst, Los)).ToList();
        if (opNaam.Count == 1) return (opNaam[0], "");
        if (opNaam.Count > 1)
            return (null, $"'{tekst}' komt {opNaam.Count} keer voor: {string.Join("; ", opNaam.Select(r => $"{v.Pad(r.Id)} (nummer {r.Id})"))}. Geef het pad of het nummer.");
        return (null, $"'{tekst}' is niet gevonden. Zie GET /api/wiki/ruimtes voor de namen en paden; een nieuwe ruimte maak je met POST /api/wiki/ruimtes.");
    }
}
