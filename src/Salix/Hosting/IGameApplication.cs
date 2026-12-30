namespace Salix;

/// <summary>Lifecycle callbacks of a game application.</summary>
public interface IGameApplication
{
    void OnLoad(SalixContext context);

    void OnFixedUpdate(SalixContext context, in FrameTime frameTime);

    void OnUpdate(SalixContext context, in FrameTime frameTime);

    void OnRender(SalixContext context, in FrameTime frameTime);

    void OnResize(SalixContext context, int width, int height);

    void OnUnload(SalixContext context);
}
