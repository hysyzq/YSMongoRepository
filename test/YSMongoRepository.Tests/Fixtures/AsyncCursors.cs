using MongoDB.Driver;

namespace MongoRepository.Tests.Fixtures;

public sealed class EmptyAsyncCursor<T> : IAsyncCursor<T>
{
    public IEnumerable<T> Current => Array.Empty<T>();

    public bool MoveNext(CancellationToken cancellationToken = default) => false;

    public bool MoveNext() => false;

    public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public void Dispose() { }
}

public sealed class SingleItemAsyncCursor<T> : IAsyncCursor<T>
{
    private bool _moved;

    public SingleItemAsyncCursor(T item)
    {
        Current = new[] { item };
    }

    public IEnumerable<T> Current { get; private set; }

    public bool MoveNext(CancellationToken cancellationToken = default)
    {
        if (_moved)
        {
            Current = Array.Empty<T>();
            return false;
        }

        _moved = true;
        return true;
    }

    public bool MoveNext() => MoveNext(default);

    public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(MoveNext(cancellationToken));

    public void Dispose() { }
}

public sealed class MultiItemAsyncCursor<T> : IAsyncCursor<T>
{
    private readonly IReadOnlyList<T> _items;
    private bool _moved;

    public MultiItemAsyncCursor(IReadOnlyList<T> items)
    {
        _items = items;
        Current = System.Array.Empty<T>();
    }

    public IEnumerable<T> Current { get; private set; }

    public bool MoveNext(CancellationToken cancellationToken = default)
    {
        if (_moved)
        {
            Current = System.Array.Empty<T>();
            return false;
        }

        _moved = true;
        Current = _items;
        return true;
    }

    public bool MoveNext() => MoveNext(default);

    public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(MoveNext(cancellationToken));

    public void Dispose() { }
}
