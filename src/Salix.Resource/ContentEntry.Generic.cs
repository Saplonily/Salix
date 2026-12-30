namespace Salix.Resource;

internal sealed class ContentEntry<T> : ContentEntry
{
    private readonly Action<T>? _onUnload;
    public override Type ResourceType => typeof(T);
    public T Value { get; }

    public ContentEntry(T value, Action<T>? onUnload)
    {
        Value = value;
        _onUnload = onUnload;
    }

    public override void Release()
    {
        if (_onUnload is not null)
        {
            _onUnload(Value);
        }
        else if (Value is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }
}

