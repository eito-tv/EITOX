using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using ModLoader.Core;
using ModLoader.Logging;

namespace ModLoader.Backgrounds;

/// <summary>
/// RAD Video Tools (Epic Games), the free Bink compressor. Its licence does not clearly allow shipping it, so EITOX downloads the
/// official installer the first time it is needed, with the user's permission, checks its Authenticode signature (RAD publishes
/// no hash, and the file changes with every release) and installs it silently into EITOX's data folder, without administrator rights.
/// </summary>
public sealed class RadVideoTools(AppDataPaths paths, HttpClient http, IOperationLog log)
{
    public const string DownloadUrl = "https://www.radgametools.com/down/Bink/RADTools.exe";
    public const string ExeName = "radvideo64.exe";

    /// <summary>The installer is about 1.3 MB; anything far larger is not it.</summary>
    public const long MaxDownloadBytes = 64L * 1024 * 1024;

    /// <summary>Organisations allowed to sign the installer (O= of the signing certificate).</summary>
    public static readonly IReadOnlyList<string> TrustedPublishers = ["Epic Games Inc.", "RAD Game Tools, Inc."];

    public string InstallDir => Path.Combine(paths.Root, "tools", "RADVideo");

    /// <summary>EITOX's own copy, or one the user installed in the usual folder; null when there is none.</summary>
    public string? FindExecutable()
    {
        string[] candidates =
        [
            Path.Combine(InstallDir, ExeName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RADVideo", ExeName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RADVideo", ExeName),
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>Downloads, verifies and installs RAD Video Tools; returns the path of radvideo64.exe.</summary>
    public async Task<string> InstallAsync(IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        var installer = Path.Combine(paths.Cache, "RADTools.exe");
        var part = installer + ".part";
        try
        {
            using (var response = await http.GetAsync(new Uri(DownloadUrl), HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength;
                if (total > MaxDownloadBytes)
                {
                    throw new ModLoaderException(ErrorCode.InvalidFormat, "La descarga de RAD Video Tools no tiene el tamaño esperado.");
                }

                await using var input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                await using var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    done += read;
                    if (done > MaxDownloadBytes)
                    {
                        throw new ModLoaderException(ErrorCode.InvalidFormat, "La descarga de RAD Video Tools no tiene el tamaño esperado.");
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    if (total is > 0)
                    {
                        progress?.Report(Math.Min(1, done / (double)total.Value));
                    }
                }
            }

            File.Move(part, installer, overwrite: true);
            var publisher = VerifySignature(installer);
            log.Info("rad-tools", $"Instalador de RAD Video Tools descargado y firmado por {publisher}.",
                new Dictionary<string, string> { ["sha256"] = AtomicFile.Sha256(installer) });

            return await RunInstallerAsync(installer, cancel).ConfigureAwait(false);
        }
        finally
        {
            foreach (var f in new[] { part, installer })
            {
                if (File.Exists(f))
                {
                    File.Delete(f);
                }
            }
        }
    }

    /// <summary>
    /// Runs the (already verified) installer silently into <see cref="InstallDir"/>. Its manifest asks for administrator
    /// rights, which a process started this way cannot request («La operación solicitada requiere elevación»). The
    /// RunAsInvoker compatibility layer of Windows runs it with the user's own rights instead: no UAC prompt, the files go to
    /// EITOX's data folder, and nothing is written system-wide (no entry in «Aplicaciones», no .bik association).
    /// </summary>
    internal async Task<string> RunInstallerAsync(string installer, CancellationToken cancel = default)
    {
        Directory.CreateDirectory(InstallDir);
        // NSIS installer: /S silent, /D= destination (must be last and unquoted).
        var info = new ProcessStartInfo(installer, $"/S /D={InstallDir}") { UseShellExecute = false, CreateNoWindow = true };
        info.Environment["__COMPAT_LAYER"] = "RunAsInvoker";
        Process process;
        try
        {
            process = Process.Start(info) ?? throw new ModLoaderException(ErrorCode.NotFound, "No se pudo iniciar el instalador de RAD Video Tools.");
        }
        catch (Win32Exception ex)
        {
            throw new ModLoaderException(ErrorCode.Unsupported, $"Windows no dejó ejecutar el instalador de RAD Video Tools ({ex.Message}).", ex);
        }

        using (process)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

            var exe = Path.Combine(InstallDir, ExeName);
            if (process.ExitCode != 0 || !File.Exists(exe))
            {
                throw new ModLoaderException(ErrorCode.NotFound, $"El instalador de RAD Video Tools terminó sin instalarlo (código {process.ExitCode}).");
            }

            log.Info("rad-tools", $"RAD Video Tools instalado en {InstallDir}.");
            return exe;
        }
    }

    /// <summary>
    /// Checks the file's Authenticode signature with Windows (WinVerifyTrust: a valid chain to a trusted root, file not altered)
    /// and that the signer is one of <see cref="TrustedPublishers"/>. Returns the signer's organisation.
    /// </summary>
    public static string VerifySignature(string file)
    {
        var result = NativeMethods.VerifyFile(file);
        if (result != 0)
        {
            throw new ModLoaderException(ErrorCode.IntegrityMismatch,
                $"El instalador de RAD Video Tools no tiene una firma digital válida (0x{result:X8}). No se ejecuta.");
        }

#pragma warning disable SYSLIB0057 // The signer certificate of a signed file; X509CertificateLoader has no equivalent.
        using var signer = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
        var organisation = signer.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        var subject = signer.SubjectName.Decode(X500DistinguishedNameFlags.UseNewLines);
        var org = subject.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("O=", StringComparison.Ordinal))?[2..].Trim('"');
        if (org is null || !TrustedPublishers.Contains(org, StringComparer.Ordinal))
        {
            throw new ModLoaderException(ErrorCode.IntegrityMismatch,
                $"El instalador está firmado por «{org ?? organisation}», no por RAD Game Tools ni Epic Games. No se ejecuta.");
        }

        return org;
    }

    private static class NativeMethods
    {
        private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        public static int VerifyFile(string path)
        {
            var filePtr = Marshal.StringToCoTaskMemUni(path);
            var fileInfo = new WinTrustFileInfo
            {
                CbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
                FilePath = filePtr,
            };
            var fileInfoPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WinTrustFileInfo>());
            var dataPtr = Marshal.AllocCoTaskMem(Marshal.SizeOf<WinTrustData>());
            try
            {
                Marshal.StructureToPtr(fileInfo, fileInfoPtr, fDeleteOld: false);
                var data = new WinTrustData
                {
                    CbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                    UiChoice = 2, // WTD_UI_NONE
                    RevocationChecks = 0, // WTD_REVOKE_NONE: works offline; the chain and the file's integrity are still checked
                    UnionChoice = 1, // WTD_CHOICE_FILE
                    File = fileInfoPtr,
                    StateAction = 1, // WTD_STATEACTION_VERIFY
                };
                Marshal.StructureToPtr(data, dataPtr, fDeleteOld: false);
                var action = GenericVerifyV2;
                var result = WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);

                data = Marshal.PtrToStructure<WinTrustData>(dataPtr);
                data.StateAction = 2; // WTD_STATEACTION_CLOSE
                Marshal.StructureToPtr(data, dataPtr, fDeleteOld: false);
                _ = WinVerifyTrust(IntPtr.Zero, ref action, dataPtr);
                return result;
            }
            finally
            {
                Marshal.FreeCoTaskMem(dataPtr);
                Marshal.FreeCoTaskMem(fileInfoPtr);
                Marshal.FreeCoTaskMem(filePtr);
            }
        }

        [DllImport("wintrust.dll", ExactSpelling = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustFileInfo
        {
            public uint CbStruct;
            public IntPtr FilePath;
            public IntPtr File;
            public IntPtr KnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinTrustData
        {
            public uint CbStruct;
            public IntPtr PolicyCallbackData;
            public IntPtr SipClientData;
            public uint UiChoice;
            public uint RevocationChecks;
            public uint UnionChoice;
            public IntPtr File;
            public uint StateAction;
            public IntPtr StateData;
            public IntPtr UrlReference;
            public uint ProvFlags;
            public uint UiContext;
            public IntPtr SignatureSettings;
        }
    }
}
