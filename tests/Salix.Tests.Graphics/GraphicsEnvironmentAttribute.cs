namespace Salix.Tests.Graphics;

[AttributeUsage(AttributeTargets.Class)]
internal sealed class GraphicsEnvironmentAttribute : ConditionBaseAttribute
{
    public GraphicsEnvironmentAttribute() : base(ConditionMode.Include)
    {
        IgnoreMessage = "Native graphics tests require Windows or Linux with an X11 DISPLAY.";
    }

    public override string GroupName => nameof(GraphicsEnvironmentAttribute);

    public override bool IsConditionMet => OperatingSystem.IsWindows() ||
        (OperatingSystem.IsLinux() && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")));
}
