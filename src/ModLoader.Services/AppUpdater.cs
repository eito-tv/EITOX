using ModLoader.Core;
using ModLoader.Logging;
using NetSparkleUpdater;
using NetSparkleUpdater.Configurations;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.Interfaces;
using NetSparkleUpdater.SignatureVerifiers;

namespace ModLoader.Services;

/// <summary>
/// New versions of EITOX from its GitHub releases (NetSparkle). Both the list of versions and the installer must be signed
/// with the team's private key, which is not on GitHub: anything else is ignored. How to publish: docs/beta/DISTRIBUCION.md.
/// </summary>
public sealed class AppUpdater : IDisposable
{
    /// <summary>The list attached to the latest release. GitHub leaves out drafts and pre-releases, so nobody is offered those.</summary>
    public const string FeedUrl = ProjectUrl + "/releases/latest/download/appcast.xml";

    public const string NewsUrl = ProjectUrl + "/releases/latest";

    private const string ProjectUrl = "https://github.com/eito-tv/EITOX";

    private readonly SparkleUpdater _sparkle;
    private readonly string _folder;
    private readonly IOperationLog _log;
    private AppCastItem? _update;

    public AppUpdater(string feedUrl, string publicKey, string installedVersion, string language, AppDataPaths paths, IOperationLog log)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _log = log;
        _folder = Path.Combine(paths.Cache, "updates");
        _sparkle = new SparkleUpdater(feedUrl, new Ed25519Checker(SecurityMode.Strict, publicKey))
        {
            LogWriter = null,
            Configuration = new InstalledApp(installedVersion),
            TmpDownloadFilePath = _folder,
            CheckServerFileName = false,
            RelaunchAfterUpdate = true,
            // The whole path: by its name alone it would not be found when EITOX is on another drive. «start», not to leave a
            // hidden console open for as long as EITOX is.
            RestartExecutableName = Environment.ProcessPath!,
            RelaunchAfterUpdateCommandPrefix = "start \"\" ",
            CustomInstallerArguments = $"/SILENT /SUPPRESSMSGBOXES /NORESTART /LANG={Lang.Known(language)}",
        };
    }

    /// <summary>The team's public key (clave-publica.txt, written by «publicar.ps1 -CrearClave»); empty while there is none.</summary>
    public static string PublicKey { get; } = ReadPublicKey();

    /// <summary>
    /// Only the Beta put by the installer: an update would turn the Developer edition into the Beta, and would install a
    /// second EITOX beside a loose copy.
    /// </summary>
    public static bool IsOffered(bool isBeta, string appFolder, string publicKey) =>
        isBeta && publicKey.Length > 0 && File.Exists(Path.Combine(appFolder, "unins000.exe"));

    /// <summary>The newer version, or null: there is none, there is no internet or the list is not signed by the team.</summary>
    public async Task<string?> CheckAsync()
    {
        DeleteDownloads();
        var found = await _sparkle.CheckForUpdatesQuietly().ConfigureAwait(false);
        if (found.Status is UpdateStatus.CouldNotDetermine)
        {
            _log.Warn("actualizar", "No se pudo comprobar si hay una versión nueva: sin internet, o la lista no lleva la firma de EITOX.");
        }

        _update = found.Status is UpdateStatus.UpdateAvailable ? found.Updates.FirstOrDefault() : null;
        return _update?.Version;
    }

    /// <summary>Downloads the installer of the version found and checks its signature; returns the file.</summary>
    public async Task<string> DownloadAsync(IProgress<double>? progress, CancellationToken cancel = default)
    {
        var update = _update ?? throw new InvalidOperationException("Call CheckAsync first.");
        cancel.ThrowIfCancellationRequested();
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sparkle.DownloadMadeProgress += (_, _, e) => progress?.Report(e.ProgressPercentage / 100d);
        _sparkle.DownloadFinished += (_, path) => done.TrySetResult(path);
        _sparkle.DownloadHadError += (_, _, error) =>
        {
            _log.Warn("actualizar", $"La descarga falló: {error.Message}");
            done.TrySetException(new ModLoaderException(ErrorCode.NotFound, "La descarga no terminó. Revisa tu internet.", error));
        };
        _sparkle.DownloadedFileIsCorrupt += (_, _) => done.TrySetException(
            new ModLoaderException(ErrorCode.IntegrityMismatch, "El instalador descargado no lleva la firma de EITOX. No se ha instalado nada."));
        using var stop = cancel.Register(_sparkle.CancelFileDownload);
        try
        {
            await _sparkle.InitAndBeginDownload(update).ConfigureAwait(false);
            // The cancellation is taken from the token: NetSparkle 3.1 reports it as a failed download or a bad signature.
            return await done.Task.WaitAsync(cancel).ConfigureAwait(false);
        }
        catch
        {
            DeleteDownloads();
            throw;
        }
    }

    /// <summary>
    /// Checks the signature again and leaves the installer waiting for EITOX to close; then it installs and opens EITOX
    /// again (the version there was, if the installation fails). <paramref name="close"/> closes EITOX.
    /// </summary>
    public async Task InstallAsync(string installer, Action close)
    {
        var update = _update ?? throw new InvalidOperationException("Call CheckAsync first.");
        InstallUpdateFailureReason? failure = null;
        _sparkle.InstallUpdateFailed += (reason, _) =>
        {
            failure = reason;
            return true;
        };
        _sparkle.CloseApplication += () => close();
        _log.Info("actualizar", $"Instalando EITOX {update.Version}.");
        await _sparkle.InstallUpdate(update, installer).ConfigureAwait(false);
        if (failure is not null)
        {
            throw new ModLoaderException(ErrorCode.IntegrityMismatch, $"No se pudo abrir el instalador ({failure}).");
        }
    }

    public void Dispose() => _sparkle.Dispose();

    /// <summary>The installer (80 MB) is of no use once EITOX is up to date.</summary>
    private void DeleteDownloads()
    {
        try
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Warn("actualizar", $"No se pudo borrar el instalador ya usado: {ex.Message}");
        }
    }

    private static string ReadPublicKey()
    {
        using var stream = typeof(AppUpdater).Assembly.GetManifestResourceStream("clave-publica.txt")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }

    /// <summary>What NetSparkle asks about the app. By default it reads the .exe and keeps notes in the registry; EITOX needs neither.</summary>
    private sealed class InstalledApp(string version) : Configuration(new Data(version))
    {
        public override void Reload()
        {
        }

        private sealed class Data(string version) : IAssemblyAccessor
        {
            public string AssemblyCompany => "Eito";
            public string AssemblyCopyright => string.Empty;
            public string AssemblyDescription => string.Empty;
            public string AssemblyTitle => "EITOX";
            public string AssemblyProduct => "EITOX";
            public string AssemblyVersion => version;
        }
    }
}
