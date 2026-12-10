namespace ModLoader.Core;

/// <summary>
/// An <see cref="IProgress{T}"/> that runs its handler right away, on the thread that reports (P-6).
/// <see cref="Progress{T}"/> created on a worker thread has no synchronization context, so it posts every report to the
/// thread pool: they can arrive out of order (a bar that goes back) or after the operation has ended. Use this one to
/// adapt reports inside a worker; the caller's own <see cref="Progress{T}"/>, created on the UI thread, keeps the order.
/// </summary>
public sealed class InlineProgress<T>(Action<T> handler) : IProgress<T>
{
    private readonly Action<T> _handler = handler ?? throw new ArgumentNullException(nameof(handler));

    public void Report(T value) => _handler(value);
}
