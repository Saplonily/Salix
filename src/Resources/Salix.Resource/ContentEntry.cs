namespace Salix.Resource;

internal abstract class ContentEntry
{
    public abstract Type ResourceType { get; }
    public abstract void Release();
}

