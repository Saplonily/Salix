namespace Salix.EC;

internal sealed partial class Tracker
{
    private sealed class TypeIndex<TSource, T> : ISceneIndex where T : class
    {
        internal readonly QueryView<T> View = new();

        public void Add(object member)
        {
            if (member is TSource && member is T value)
            {
                View.Items.Add(value);
            }
        }

        public void Remove(object member)
        {
            if (member is TSource && member is T value)
            {
                View.Remove(value);
            }
        }
    }
}
