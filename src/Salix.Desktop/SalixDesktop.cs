using Salix.Graphics.DirectX11;
using Salix.Graphics.Dummy;
using Salix.Graphics.OpenGL33;
using Salix.IO;
using Salix.Platform.Dummy;
using Salix.Platform.Linux;
using Salix.Platform.Win32;

namespace Salix;

/// <summary>Configures desktop backends and drives the blocking desktop loop.</summary>
public static partial class SalixDesktop
{
    /// <summary>Reads loose assets relative to the application base directory, independently of the working directory.</summary>
    public static IBlobSource<string> CreateAssetSource(string contentRoot = "Content")
        => new FileSystemBlobSource(Path.Combine(AppContext.BaseDirectory, contentRoot));

    /// <summary>Creates a builder for Windows or Linux. SALIX_HEADLESS=1 overrides SALIX_GRAPHICS and selects both Dummy backends.</summary>
    public static SalixApplicationBuilder CreateBuilder()
    {
        SalixApplicationBuilder builder = SalixApplicationBuilder.Create();
        if (Environment.GetEnvironmentVariable("SALIX_HEADLESS") == "1")
        {
            return builder.UsePlatform(new DummyPlatformBackend()).UseGraphics(new DummyGraphicsBackend());
        }

        string graphics = Environment.GetEnvironmentVariable("SALIX_GRAPHICS") ?? string.Empty;
        bool useOpenGL = graphics.Equals("OpenGL33", StringComparison.OrdinalIgnoreCase);
        if (OperatingSystem.IsWindows())
        {
            if (graphics.Length != 0 && !useOpenGL && !graphics.Equals("DirectX11", StringComparison.OrdinalIgnoreCase))
            {
                throw new SalixBackendException(SR.UnsupportedGraphicsBackend(graphics, "DirectX11, OpenGL33"));
            }

            return builder.UsePlatform(new Win32PlatformBackend())
                .UseGraphics(useOpenGL ? new OpenGL33GraphicsBackend() : new DirectX11GraphicsBackend());
        }

        if (OperatingSystem.IsLinux())
        {
            if (graphics.Length != 0 && !useOpenGL)
            {
                throw new SalixBackendException(SR.UnsupportedGraphicsBackend(graphics, "OpenGL33"));
            }

            return builder.UsePlatform(new LinuxPlatformBackend()).UseGraphics(new OpenGL33GraphicsBackend());
        }

        throw new PlatformNotSupportedException(SR.UnsupportedPlatform);
    }
}
