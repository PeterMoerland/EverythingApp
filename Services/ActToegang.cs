using System.Reflection;
using EverythingApp.Models;

namespace EverythingApp.Services;

/// <summary>
/// Persoonlijke Activity boards (wens Peter 10-12-2026): een vrij board dat alleen zijn eigenaar ziet
/// (ActivityBoards.PersoonlijkVan, script ActivityBoard_Persoonlijk_MariaDB.sql). Ook Directie ziet het niet.
///
/// Alle regels zitten hier, in één laag om de repository heen, zodat het scherm en de API (Claude) precies hetzelfde
/// doen: <see cref="Voor"/> geeft een repository die voor deze kijker
/// - boards van een ander weglaat uit de lijst, het zoeken en "open activiteiten van";
/// - een board of activiteit van een ander behandelt alsof hij niet bestaat (laden geeft null, wijzigen een fout);
/// - op een persoonlijk board alleen de eigenaar laat toewijzen;
/// - geen koppeling toelaat tussen een persoonlijk board en een ander board (anders stond de titel van het kaartje op
///   het andere board);
/// - een persoonlijk board niet aan een project, werkorder of klant laat hangen.
/// Alles wat hier niet genoemd is, gaat ongewijzigd door.
/// </summary>
/// <summary>Een regel van de persoonlijke boards houdt dit tegen; de tekst is voor de gebruiker.</summary>
public class ActToegangException(string bericht) : InvalidOperationException(bericht)
{
    public bool BestaatNiet => Message == ActToegang.BestaatNiet;
}

public class ActToegang : DispatchProxy
{
    private IActivityBoardRepository _repo = null!;
    private Func<int?> _kijker = () => null;

    public const string BestaatNiet = "Dit board bestaat niet (meer).";

    /// <summary>De repository zoals <paramref name="kijker"/> (werknemer-id, null = onbekend) hem mag zien.</summary>
    public static IActivityBoardRepository Voor(IActivityBoardRepository repo, Func<int?> kijker)
    {
        var p = Create<IActivityBoardRepository, ActToegang>();
        var t = (ActToegang)(object)p;
        t._repo = repo; t._kijker = kijker;
        return p;
    }

    /// <summary>Mag deze kijker het board zien? (eigenaar null = geen persoonlijk board)</summary>
    public static bool Mag(int? eigenaar, int? kijker) => eigenaar is null || eigenaar == kijker;

    /// <summary>Mag deze kijker dit board zien? Voor plekken buiten de repository om (plaatjes, bijlagen).</summary>
    public static async Task<bool> MagBoardAsync(IActivityBoardRepository repo, int boardId, int? kijker)
        => !(await repo.PersoonlijkeBoardsAsync()).TryGetValue(boardId, out var eigenaar) || eigenaar == kijker;

    /// <summary>Mag deze kijker dit bestand uit de filestore zien? Alleen nee bij een bijlage of afbeelding van het
    /// persoonlijke board van een ander.</summary>
    public static async Task<bool> MagBestandAsync(IActivityBoardRepository repo, int fileStoreId, int? kijker)
    {
        if ((await repo.PersoonlijkeBoardsAsync()).Count == 0) return true;
        return await repo.BoardVanBestandAsync(fileStoreId) is not int b || await MagBoardAsync(repo, b, kijker);
    }

    private async Task<bool> MagBoard(int boardId)
        => !(await _repo.PersoonlijkeBoardsAsync()).TryGetValue(boardId, out var eigenaar) || eigenaar == _kijker();

    private async Task<bool> MagActiviteit(int activiteitId)
        => await _repo.BoardVanActiviteitAsync(activiteitId) is not int b || await MagBoard(b);

    protected override object? Invoke(MethodInfo? m, object?[]? args)
    {
        args ??= Array.Empty<object?>();
        switch (m!.Name)
        {
            case nameof(IActivityBoardRepository.GetBoardsAsync): return Boards();
            case nameof(IActivityBoardRepository.LaadAsync): return Laad((int)args[0]!);
            case nameof(IActivityBoardRepository.BoardVanActiviteitAsync): return BoardVan((int)args[0]!);
            case nameof(IActivityBoardRepository.MijnOpenAsync): return MijnOpen((int)args[0]!);
            case nameof(IActivityBoardRepository.ZoekActiviteitenAsync): return Zoek((string)args[0]!, (int)args[1]!, (int?)args[2]);
            case nameof(IActivityBoardRepository.NieuwVrijBoardAsync): return NieuwVrij((string)args[0]!, (int?)args[1], (int?)args[2]);
            case nameof(IActivityBoardRepository.ZetPersoonlijkAsync): return ZetPersoonlijk((int)args[0]!, (int?)args[1]);
            case nameof(IActivityBoardRepository.KoppelBoardAsync): return KoppelBoard((int)args[0]!, (int?)args[1], (int?)args[2], (int?)args[3]);
            case nameof(IActivityBoardRepository.NieuweActiviteitAsync): return NieuweActiviteit((int)args[0]!, (Activiteit)args[1]!, (int?)args[2]);
            case nameof(IActivityBoardRepository.ZetKoppelingenAsync):
                return ZetKoppelingen((int)args[0]!, (string)args[1]!, (IReadOnlyCollection<int>)args[2]!, (int?)args[3]);
            case nameof(IActivityBoardRepository.NieuweKoppelingAsync): return NieuweKoppeling((int)args[0]!, (int)args[1]!, (string)args[2]!, (int?)args[3]);
        }

        // de rest: begint het met een board of een activiteit, dan eerst kijken of deze kijker erbij mag
        var p = m.GetParameters();
        if (p.Length > 0 && p[0].ParameterType == typeof(int) && p[0].Name is "boardId" or "activiteitId" && typeof(Task).IsAssignableFrom(m.ReturnType))
        {
            var id = (int)args[0]!;
            var mag = p[0].Name == "boardId" ? MagBoard(id) : MagActiviteit(id);
            if (m.ReturnType == typeof(Task)) return Bewaakt(mag, () => (Task)Door(m, args)!);
            var soort = m.ReturnType.GetGenericArguments()[0];
            return typeof(ActToegang).GetMethod(nameof(BewaaktT), BindingFlags.NonPublic | BindingFlags.Static)!
                                     .MakeGenericMethod(soort).Invoke(null, new object[] { mag, new Func<object?>(() => Door(m, args)) });
        }
        return Door(m, args);
    }

    private object? Door(MethodInfo m, object?[] args)
    {
        try { return m.Invoke(_repo, args); }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    private static async Task Bewaakt(Task<bool> mag, Func<Task> werk)
    {
        if (!await mag) throw new ActToegangException(BestaatNiet);
        await werk();
    }

    private static async Task<T> BewaaktT<T>(Task<bool> mag, Func<object?> werk)
    {
        if (!await mag) throw new ActToegangException(BestaatNiet);
        return await (Task<T>)werk()!;
    }

    // ------------------------------------------------------------------ lezen

    private async Task<List<ActBoardRegel>> Boards()
    {
        var lijst = await _repo.GetBoardsAsync();
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.Count == 0) return lijst;
        var ik = _kijker();
        return lijst.Where(b => !pers.TryGetValue(b.BoardId, out var e) || e == ik)
                    .Select(b => pers.TryGetValue(b.BoardId, out var e) ? b with { PersoonlijkVan = e } : b).ToList();
    }

    private async Task<ActBoardData?> Laad(int boardId)
    {
        var pers = await _repo.PersoonlijkeBoardsAsync();
        int? eigenaar = pers.TryGetValue(boardId, out var e) ? e : null;
        if (!Mag(eigenaar, _kijker())) return null;
        var d = await _repo.LaadAsync(boardId);
        if (d is not null && eigenaar is not null) d.Board = d.Board with { PersoonlijkVan = eigenaar };
        return d;
    }

    private async Task<int?> BoardVan(int activiteitId)
        => await _repo.BoardVanActiviteitAsync(activiteitId) is int b && await MagBoard(b) ? b : null;

    private async Task<List<ActMijn>> MijnOpen(int werknemerId)
    {
        var lijst = await _repo.MijnOpenAsync(werknemerId);
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.Count == 0) return lijst;
        var ik = _kijker();
        return lijst.Where(a => !pers.TryGetValue(a.BoardId, out var e) || e == ik).ToList();
    }

    /// <summary>
    /// Zoeken om te koppelen. Vanaf een persoonlijk board alleen kaartjes van dat board; vanaf een ander board geen
    /// kaartjes van persoonlijke boards (ook niet de eigen: koppelen kan toch niet). Zonder board (de API): de eigen
    /// persoonlijke kaartjes wel, die van een ander niet.
    /// </summary>
    private async Task<List<ActKoppelDoel>> Zoek(string zoek, int max, int? vanBoardId)
    {
        var lijst = await _repo.ZoekActiviteitenAsync(zoek, max, vanBoardId);
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.Count == 0) return lijst;
        var ik = _kijker();
        if (vanBoardId is int van && pers.ContainsKey(van)) return lijst.Where(a => a.BoardId == van && pers[van] == ik).ToList();
        return lijst.Where(a => !pers.TryGetValue(a.BoardId, out var e) || (vanBoardId is null && e == ik)).ToList();
    }

    // ------------------------------------------------------------------ wijzigen

    private Task<int> NieuwVrij(string naam, int? door, int? persoonlijkVan)
    {
        if (persoonlijkVan is not null && persoonlijkVan != _kijker())
            throw new ActToegangException("Een persoonlijk board kun je alleen voor jezelf maken.");
        return _repo.NieuwVrijBoardAsync(naam, door, persoonlijkVan);
    }

    /// <summary>Persoonlijk maken (eigenaar = de kijker) of weer openbaar (null). Geeft de reden als het niet kan.</summary>
    private async Task<string?> ZetPersoonlijk(int boardId, int? eigenaar)
    {
        var ik = _kijker();
        if (!await _repo.PersoonlijkAanwezigAsync()) return "Persoonlijke boards kan pas na ActivityBoard_Persoonlijk_MariaDB.sql.";
        if (!await MagBoard(boardId)) return BestaatNiet;
        if (eigenaar is null) return await _repo.ZetPersoonlijkAsync(boardId, null);       // openbaar maken: alleen de eigenaar komt hier
        if (ik is null || eigenaar != ik) return "Een board kun je alleen voor jezelf persoonlijk maken.";
        var d = await _repo.LaadAsync(boardId);
        if (d is null) return BestaatNiet;
        if (d.Board.Soort != ActBoardSoort.Vrij) return "Alleen een vrij board kan persoonlijk zijn. Maak het eerst los van het project, de werkorder of de klant.";
        if (d.Board.AangemaaktDoor != ik) return "Alleen wie het board heeft aangemaakt, kan het persoonlijk maken.";
        if (d.Activiteiten.Any(a => a.Personen.Any(p => p != ik) || (a.GemaaktDoor is int maker && maker != ik)))
            return "Op dit board staan activiteiten van of voor collega's. Die zouden zij dan niet meer kunnen zien.";
        if (d.Activiteiten.Any(a => a.Koppelingen.Any(k => k.AnderBoardId != boardId)))
            return "Er zijn activiteiten gekoppeld aan activiteiten op een ander board. Haal die koppelingen eerst weg.";
        return await _repo.ZetPersoonlijkAsync(boardId, ik);
    }

    private async Task<string?> KoppelBoard(int boardId, int? projectId, int? relatieId, int? werkorderId)
    {
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.TryGetValue(boardId, out var e))
        {
            if (e != _kijker()) return BestaatNiet;
            if (projectId is not null || relatieId is not null || werkorderId is not null)
                return "Een persoonlijk board kan niet aan een project, werkorder of klant hangen. Maak het eerst openbaar.";
        }
        return await _repo.KoppelBoardAsync(boardId, projectId, relatieId, werkorderId);
    }

    private const string AlleenJezelf = "Op een persoonlijk board kun je alleen jezelf toewijzen.";

    private async Task<int> NieuweActiviteit(int boardId, Activiteit a, int? door)
    {
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.TryGetValue(boardId, out var e))
        {
            if (e != _kijker()) throw new ActToegangException(BestaatNiet);
            if (a.Personen.Any(p => p != e)) throw new ActToegangException(AlleenJezelf);
            // een kaartje op je eigen board is van jou: standaard aan jezelf toegewezen (wens Peter 10-12-2026)
            if (a.Personen.Count == 0) a.Personen.Add(e);
        }
        return await _repo.NieuweActiviteitAsync(boardId, a, door);
    }

    private async Task ZetKoppelingen(int activiteitId, string soort, IReadOnlyCollection<int> ids, int? door)
    {
        if (await _repo.BoardVanActiviteitAsync(activiteitId) is int b && (await _repo.PersoonlijkeBoardsAsync()).TryGetValue(b, out var e))
        {
            if (e != _kijker()) throw new ActToegangException(BestaatNiet);
            if (soort == "personen" && ids.Any(p => p != e)) throw new ActToegangException(AlleenJezelf);
        }
        await _repo.ZetKoppelingenAsync(activiteitId, soort, ids, door);
    }

    private async Task<int> NieuweKoppeling(int vanId, int naarId, string soort, int? door)
    {
        var pers = await _repo.PersoonlijkeBoardsAsync();
        if (pers.Count > 0)
        {
            var van = await _repo.BoardVanActiviteitAsync(vanId);
            var naar = await _repo.BoardVanActiviteitAsync(naarId);
            var ik = _kijker();
            foreach (var b in new[] { van, naar })
                if (b is int id && pers.TryGetValue(id, out var e) && e != ik) throw new ActToegangException("Deze activiteit bestaat niet (meer).");
            if (van != naar && ((van is int v && pers.ContainsKey(v)) || (naar is int n && pers.ContainsKey(n))))
                throw new ActToegangException("Een activiteit op een persoonlijk board kan alleen gekoppeld worden aan een activiteit op hetzelfde board.");
        }
        return await _repo.NieuweKoppelingAsync(vanId, naarId, soort, door);
    }
}
