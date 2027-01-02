namespace Salix.Graphics.DirectX11;

/// <summary>
/// Handle table encoded as slot plus generation. Released slots are reused, but the generation increment keeps stale handles from matching.
/// </summary>
internal sealed class ResourceTable<T>
    where T : class
{
    private struct Slot
    {
        public T? Value;
        public uint Generation;
    }

    private readonly List<Slot> _slots = [];
    private readonly Stack<int> _freeSlots = [];

    public ResourceId Add(T value)
    {
        if (_freeSlots.Count > 0)
        {
            int index = _freeSlots.Pop();
            Slot slot = _slots[index];
            slot.Value = value;
            _slots[index] = slot;
            return Encode(index, slot.Generation);
        }

        _slots.Add(new Slot { Value = value, Generation = 1 });
        return Encode(_slots.Count - 1, 1);
    }

    public T Get(ResourceId id)
    {
        if (TryGet(id, out T? value))
        {
            return value!;
        }

        throw new InvalidOperationException(SR.ResourceNotFound(id));
    }

    public bool TryGet(ResourceId id, out T? value)
    {
        value = null;

        if (!id.IsValid)
        {
            return false;
        }

        int index = (int)(id.RawValue & 0xFFFF_FFFFUL) - 1;
        uint generation = (uint)(id.RawValue >> 32);

        if (index < 0 || index >= _slots.Count)
        {
            return false;
        }

        Slot slot = _slots[index];
        if (slot.Value is null || slot.Generation != generation)
        {
            return false;
        }

        value = slot.Value;
        return true;
    }

    public T Remove(ResourceId id)
    {
        if (!id.IsValid)
        {
            throw new InvalidOperationException(SR.ResourceNotFound(id));
        }

        int index = (int)(id.RawValue & 0xFFFF_FFFFUL) - 1;
        uint generation = (uint)(id.RawValue >> 32);

        if (index < 0 || index >= _slots.Count)
        {
            throw new InvalidOperationException(SR.ResourceNotFound(id));
        }

        Slot slot = _slots[index];
        if (slot.Value is null || slot.Generation != generation)
        {
            throw new InvalidOperationException(SR.ResourceNotFound(id));
        }

        T value = slot.Value!;
        slot.Value = null;
        slot.Generation = slot.Generation == uint.MaxValue ? 1u : slot.Generation + 1;
        _slots[index] = slot;
        _freeSlots.Push(index);

        return value;
    }

    /// <summary>Removes and returns every surviving resource, used by the device teardown path.</summary>
    public List<T> Drain()
    {
        List<T> values = [];

        foreach (Slot slot in _slots)
        {
            if (slot.Value is not null)
            {
                values.Add(slot.Value);
            }
        }

        _slots.Clear();
        _freeSlots.Clear();
        return values;
    }

    private static ResourceId Encode(int index, uint generation)
        => new(((ulong)generation << 32) | (uint)(index + 1));
}

