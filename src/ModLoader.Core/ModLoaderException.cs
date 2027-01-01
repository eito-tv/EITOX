namespace ModLoader.Core;

/// <summary>Stable error codes so callers (UI, CLI, tests) can react without parsing messages.</summary>
public enum ErrorCode
{
    Unknown = 0,
    InvalidPath,
    PathOutsideRoot,
    NotFound,
    InvalidFormat,
    GameRunning,
    Conflict,
    IntegrityMismatch,
    NotOwned,
    InsufficientSpace,
    Cancelled,
    Unsupported,
    AccessDenied,
}

public sealed class ModLoaderException : Exception
{
    public ModLoaderException(ErrorCode code, string message, Exception? inner = null)
        : base(message, inner) => Code = code;

    public ModLoaderException() : this(ErrorCode.Unknown, "Error desconocido.") { }

    public ModLoaderException(string message) : this(ErrorCode.Unknown, message) { }

    public ModLoaderException(string message, Exception inner) : this(ErrorCode.Unknown, message, inner) { }

    public ErrorCode Code { get; }
}
