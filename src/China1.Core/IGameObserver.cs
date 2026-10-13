namespace China1.Core;

public interface IGameObserver : IAsyncDisposable
{
    event EventHandler<GameSnapshot>? Snapshot;
    event EventHandler<string>? Status;
    Task<IReadOnlyList<ClientCandidate>> DiscoverAsync(CancellationToken cancellationToken = default);
    Task ObserveAsync(int processId, CancellationToken cancellationToken);
}
