using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Actions;

internal static class Bindings
{
    internal static ImmutableArray<TEvaluator> Instantiate<TBinding, TEvaluator>(
        this ImmutableArray<TBinding> bindings, Func<TBinding, TEvaluator> create) where TBinding : class
    {
        if (bindings.IsDefault)
        {
            throw new ArgumentException(SR.InvalidBindings, nameof(bindings));
        }
        var instances = ImmutableArray.CreateBuilder<TEvaluator>(bindings.Length);
        foreach (TBinding binding in bindings)
        {
            if (binding is null)
            {
                throw new ArgumentException(SR.InvalidBindings, nameof(bindings));
            }
            instances.Add(create(binding));
        }
        return instances.MoveToImmutable();
    }
}

