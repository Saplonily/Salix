namespace Salix;

internal sealed class PointerContactBuffer
{
    internal readonly List<PointerContact> Contacts = [];
    internal readonly List<int> Active = [];
    internal readonly List<int> Ended = [];
    internal int FirstStarted { get; private set; }

    internal void Clear()
    {
        FirstStarted = 0;
        Contacts.Clear();
        Active.Clear();
        Ended.Clear();
    }

    internal void BeginWindow()
    {
        // Active indices are in press order, so compacting in place cannot overwrite an unread contact.
        for (int i = 0; i < Active.Count; i++)
        {
            Contacts[i] = Contacts[Active[i]] with { StartEventIndex = null, Delta = default };
            Active[i] = i;
        }
        Contacts.RemoveRange(Active.Count, Ended.Count);
        FirstStarted = Active.Count;
        Ended.Clear();
    }

    internal void Start(PointerContactId id, in InputEvent item, int eventIndex)
    {
        PointerEvent sample = new(item, eventIndex);
        Active.Add(Contacts.Count);
        Contacts.Add(new PointerContact
        {
            Id = id, Pointer = sample.Pointer, Button = sample.Button, Tool = sample.Tool, Pressure = sample.Pressure,
            StartEventIndex = eventIndex, StartTimestampSeconds = item.TimestampSeconds,
            StartPosition = item.Position, Position = item.Position
        });
    }

    internal void MoveMouse(in InputEvent item)
    {
        foreach (int index in Active)
        {
            PointerContact contact = Contacts[index];
            if (contact.Pointer.Type == PointerType.Mouse)
                Contacts[index] = contact with { Position = item.Position, Delta = contact.Delta + item.Delta };
        }
    }

    internal bool Update(ref InputEvent item, int eventIndex)
    {
        PointerEvent sample = new(item, eventIndex);
        for (int i = 0; i < Active.Count; i++)
        {
            int index = Active[i];
            PointerContact contact = Contacts[index];
            if (contact.Pointer != sample.Pointer || contact.Button != sample.Button) continue;

            bool canceled = sample.Kind == PointerEventKind.Cancel;
            if (contact.Tool is TouchTool tool)
            {
                item = canceled
                    ? item with { TouchTool = tool, Position = contact.Position, Pressure = contact.Pressure }
                    : item with { TouchTool = tool, Delta = item.Position - contact.Position };
            }
            contact = contact with { Position = item.Position, Delta = contact.Delta + item.Delta, Pressure = item.Pressure };
            if (sample.Kind != PointerEventKind.Move)
            {
                contact = contact with
                {
                    State = canceled ? PointerContactState.Canceled : PointerContactState.Released,
                    EndEventIndex = eventIndex, TimestampSeconds = item.TimestampSeconds
                };
                Active.RemoveAt(i);
                Ended.Add(index);
            }
            Contacts[index] = contact;
            return true;
        }
        // A reset can discard a contact before its last native samples arrive.
        return false;
    }
}
