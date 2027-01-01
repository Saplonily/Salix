namespace Salix;

public enum PointerType : byte
{
    Mouse,
    Touch
}

/// <summary>Identifies a pointer, not a press. A touch ID can be reused after the touch ends.</summary>
public readonly record struct PointerId
{
    public PointerType Type { get; }
    public int Id { get; }
    public bool IsMouse => Type == PointerType.Mouse;
    public bool IsTouch => Type == PointerType.Touch;

    internal PointerId(PointerType type, int id)
    {
        Type = type;
        Id = id;
    }
}

/// <summary>Identifies one press within a session, across both frame and fixed input windows.</summary>
public readonly record struct PointerContactId
{
    public long Value { get; }

    internal PointerContactId(long value) => Value = value;
}
