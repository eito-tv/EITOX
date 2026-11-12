using System.Reflection;

namespace ModLoader.App.Infrastructure;

/// <summary>
/// Which interface this build shows. One code base, two builds: <c>-p:EitoxEdition=Beta</c> (simplified, for testers)
/// or <c>Full</c> (every tool, the default for development). The Beta only hides things; nothing is removed from the code.
/// </summary>
public static class AppEdition
{
    private static readonly Assembly App = typeof(AppEdition).Assembly;

    public static bool IsBeta { get; } = string.Equals(
        App.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "EitoxEdition")?.Value, "Beta", StringComparison.OrdinalIgnoreCase);

    /// <summary>Full version with its prerelease label, e.g. «0.6.0-beta.1».</summary>
    public static string Version { get; } =
        App.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? App.GetName().Version?.ToString(3) ?? "0.0.0";

    public static bool IsPrerelease => Version.Contains('-', StringComparison.Ordinal);

    /// <summary>«EITOX 0.6.0-beta.1» (and «· Developer» on the full build, so the two are never confused).</summary>
    public static string DisplayName => IsBeta ? $"EITOX {Version}" : $"EITOX {Version} · Developer";

    /// <summary>Single-instance mutex; the installer uses the same name to ask for EITOX to be closed.</summary>
    public const string MutexName = @"Local\EITOX.SingleInstance";
}
