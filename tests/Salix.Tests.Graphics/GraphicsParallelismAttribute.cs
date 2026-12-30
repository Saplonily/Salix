using Salix.Tests.Graphics;

[assembly: GraphicsParallelism]

namespace Salix.Tests.Graphics;

[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class GraphicsParallelismAttribute : ParallelizeAttribute
{
    public GraphicsParallelismAttribute()
    {
        Scope = ExecutionScope.ClassLevel;

        // Each Linux backend owns an independent X11 display connection and GLX context.
        Workers = 4;
    }
}
