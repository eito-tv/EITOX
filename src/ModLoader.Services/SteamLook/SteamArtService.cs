using System.Text.Json;
using System.Text.Json.Serialization;
using ModLoader.Backup;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Steam;

namespace ModLoader.Services.SteamLook;

/// <summary>Whose picture Steam shows.</summary>
public enum SteamArtOwner
{
    /// <summary>The original one.</summary>
    Game,

    /// <summary>One put with EITOX.</summary>
    Mine,

    /// <summary>One the player put in Steam itself or with another program.</summary>
    Player,
}

/// <param name="Original">The file of the original one; null when Steam has not downloaded it.</param>
/// <param name="Own">The file of the one put over it; null when there is none.</param>
/// <param name="HasPrevious">There is one of <see cref="SteamArtOwner.Player"/> kept from before.</param>
public sealed record SteamArtPiece(SteamArtKind Kind, string? Original, string? Own, SteamArtOwner Owner, bool HasPrevious)
{
    public string? Shown => Own ?? Original;
}

public sealed record SteamArtLook(SteamAccount Account, IReadOnlyList<SteamArtPiece> Pieces)
{
    public SteamArtPiece Of(SteamArtKind kind) => Pieces.First(p => p.Kind == kind);
}

/// <summary>
/// Changes how the game looks in the player's Steam. Only four files of their own folder of Steam are written; the game and the
/// original pictures are not touched, and one the player had put by themselves is kept.
/// </summary>
public sealed class SteamArtService(SteamLocator steam, AppDataPaths paths, TransactionJournal journal, IOperationLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    /// <summary>What each account has from EITOX, by its hash: the same names are used by everybody.</summary>
    private string NotesFile => Path.Combine(paths.Config, "steam-portadas.json");

    /// <summary>Null when Steam is not on this PC or nobody has signed in.</summary>
    public SteamArtLook? Read() => Account() is { } account ? new SteamArtLook(account, [.. Enum.GetValues<SteamArtKind>().Select(k => Read(account, k))]) : null;

    /// <param name="png">With the measures of <see cref="SteamArtPainter.SizeOf"/>.</param>
    public void Put(SteamArtKind kind, byte[] png)
    {
        ArgumentNullException.ThrowIfNull(png);
        var account = RequireAccount();
        var target = SteamArtFiles.Places(account, kind).First(p => Path.GetExtension(p) == ".png");
        Change($"Poner {NameOf(kind)} de Left 4 Dead 2 en Steam", account, kind, keep: true, () => AtomicFile.WriteAllBytes(target, png), target, AtomicFile.Sha256(png));
    }

    /// <summary>The original one again.</summary>
    public void Restore(SteamArtKind kind) =>
        Change($"Volver a {NameOf(kind)} original en Steam", RequireAccount(), kind, keep: true, () => { }, null, null);

    /// <summary>The one the player had before EITOX changed it.</summary>
    public void RestorePrevious(SteamArtKind kind)
    {
        var account = RequireAccount();
        var kept = Previous(account, kind) ?? throw new ModLoaderException(ErrorCode.NotFound, "Ya no está la imagen que tenías antes.");
        var target = Path.Combine(SteamArtFiles.Folder(account), SteamArtFiles.NameOf(kind) + Path.GetExtension(kept));
        Change($"Volver a {NameOf(kind)} que tenías en Steam", account, kind, keep: false, () =>
        {
            AtomicFile.WriteAllBytes(target, File.ReadAllBytes(kept));
            File.Delete(kept);
        }, target, null);
    }

    /// <summary>«la portada», for the messages.</summary>
    public static string NameOf(SteamArtKind kind) => kind switch
    {
        SteamArtKind.Cover => "la portada",
        SteamArtKind.Hero => "el fondo",
        SteamArtKind.Logo => "el logo",
        _ => "la portada amplia",
    };

    private SteamArtPiece Read(SteamAccount account, SteamArtKind kind)
    {
        var own = SteamArtFiles.Own(account, kind);
        var owner = own is null ? SteamArtOwner.Game : IsMine(account, kind, own) ? SteamArtOwner.Mine : SteamArtOwner.Player;
        return new SteamArtPiece(kind, steam.FindSteamRoot() is { } root ? SteamArtFiles.Original(root, kind) : null, own, owner, Previous(account, kind) is not null);
    }

    /// <summary>Takes away what there was and writes what comes, all or nothing.</summary>
    /// <param name="keep">What the player had put is kept aside.</param>
    /// <param name="hash">Of what is written, when it is ours.</param>
    private void Change(string label, SteamAccount account, SteamArtKind kind, bool keep, Action write, string? target, string? hash)
    {
        var places = SteamArtFiles.Places(account, kind);
        var kept = KeptFiles(account, kind);
        using var tx = journal.Begin(label, [.. places, .. kept, NotesFile]);
        foreach (var file in places.Concat(kept).Append(NotesFile))
        {
            tx.TrackCreated(file);
        }

        tx.Step("imagen", () =>
        {
            if (keep && SteamArtFiles.Own(account, kind) is { } now && !IsMine(account, kind, now))
            {
                Directory.CreateDirectory(KeptFolder(account));
                kept.ForEach(File.Delete);
                File.Copy(now, kept.First(k => Path.GetExtension(k).Equals(Path.GetExtension(now), StringComparison.OrdinalIgnoreCase)));
            }

            if (target is not null)
            {
                Directory.CreateDirectory(SteamArtFiles.Folder(account));
                write();
            }

            foreach (var old in places.Where(p => p != target))
            {
                File.Delete(old);
            }

            Note(account, kind, hash);
        });
        tx.Commit();
        log.Info("steam", label);
    }

    private SteamAccount? Account() => steam.FindSteamRoot() is { } root ? SteamAccount.Current(root, steam.ActiveUser) : null;

    private SteamAccount RequireAccount() => Account() ?? throw new ModLoaderException(ErrorCode.NotFound, "No encontramos tu cuenta de Steam en este PC. Abre Steam, entra a tu cuenta y prueba otra vez.");

    private string KeptFolder(SteamAccount account) => Path.Combine(paths.Storage, "steam-anteriores", account.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private string? Previous(SteamAccount account, SteamArtKind kind) =>
        KeptFiles(account, kind).FirstOrDefault(File.Exists);

    private List<string> KeptFiles(SteamAccount account, SteamArtKind kind) => [.. SteamArtFiles.Extensions.Select(e => Path.Combine(KeptFolder(account), kind + e))];

    private bool IsMine(SteamAccount account, SteamArtKind kind, string file) =>
        Notes().TryGetValue(account.Id, out var mine) && mine.TryGetValue(kind, out var hash) && AtomicFile.Sha256(file) == hash;

    private Dictionary<uint, Dictionary<SteamArtKind, string>> Notes()
    {
        try
        {
            return File.Exists(NotesFile) ? JsonSerializer.Deserialize<Dictionary<uint, Dictionary<SteamArtKind, string>>>(File.ReadAllText(NotesFile), Json) ?? [] : [];
        }
        catch (JsonException ex)
        {
            log.Warn("steam", $"No se pudo leer qué imágenes puso EITOX en Steam ({ex.Message}): se tratan como del jugador y no se pierde ninguna.");
            return [];
        }
    }

    private void Note(SteamAccount account, SteamArtKind kind, string? hash)
    {
        var notes = Notes();
        var mine = notes.TryGetValue(account.Id, out var known) ? known : notes[account.Id] = [];
        if (hash is null)
        {
            mine.Remove(kind);
        }
        else
        {
            mine[kind] = hash;
        }

        AtomicFile.WriteAllText(NotesFile, JsonSerializer.Serialize(notes, Json));
    }
}
