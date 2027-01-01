using System.Runtime.CompilerServices;

namespace Salix;

/// <summary>A value snapshot of held keys and mouse buttons. Applying events only changes this copy.</summary>
public struct InputState
{
    // KeyCode uses the byte-sized virtual-key space. Mouse buttons occupy the last word.
    private const int WordCount = 5;

    [InlineArray(WordCount)]
    private struct Words
    {
        private ulong _first;
    }

    private Words _held;

    public readonly bool IsKeyDown(KeyCode key) =>
        (uint)key < 256 && (_held[(int)key >> 6] & (1UL << ((int)key & 63))) != 0;

    public readonly bool IsMouseButtonDown(MouseButton button) =>
        (uint)button < 64 && (_held[4] & (1UL << (int)button)) != 0;

    /// <summary>Applies one event and returns whether any held state changed, including generic modifiers.</summary>
    public bool Apply(in InputEvent item)
    {
        if (item.Kind is InputEventKind.MouseButton or InputEventKind.MouseButtonCancel)
        {
            return (uint)item.Button < 64 && Set(4, (int)item.Button, item.IsDown);
        }
        if (item.Kind != InputEventKind.Key || (uint)item.Key >= 256)
        {
            return false;
        }

        bool changed = SetKey(item.Key, item.IsDown);
        switch (item.Key)
        {
        case KeyCode.LeftShift or KeyCode.RightShift:
            changed |= SetKey(KeyCode.Shift, IsKeyDown(KeyCode.LeftShift) || IsKeyDown(KeyCode.RightShift));
            break;
        case KeyCode.LeftControl or KeyCode.RightControl:
            changed |= SetKey(KeyCode.Control, IsKeyDown(KeyCode.LeftControl) || IsKeyDown(KeyCode.RightControl));
            break;
        case KeyCode.LeftAlt or KeyCode.RightAlt:
            changed |= SetKey(KeyCode.Alt, IsKeyDown(KeyCode.LeftAlt) || IsKeyDown(KeyCode.RightAlt));
            break;
        }
        return changed;
    }

    private bool SetKey(KeyCode key, bool down) => Set((int)key >> 6, (int)key & 63, down);

    private bool Set(int word, int bit, bool down)
    {
        ulong mask = 1UL << bit;
        ulong before = _held[word];
        _held[word] = down ? before | mask : before & ~mask;
        return before != _held[word];
    }

    internal readonly void AccumulateEdges(in InputState before, ref InputState pressed, ref InputState released)
    {
        for (int i = 0; i < WordCount; i++)
        {
            pressed._held[i] |= _held[i] & ~before._held[i];
            released._held[i] |= before._held[i] & ~_held[i];
        }
    }
}
