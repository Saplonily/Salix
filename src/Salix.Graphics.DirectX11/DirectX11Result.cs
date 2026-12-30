using System.Runtime.InteropServices;

namespace Salix.Graphics.DirectX11;

/// <summary>Describes the results of Direct3D 11 calls that report a failure to the caller.</summary>
internal static class DirectX11Result
{
    /// <summary>Returns the system description of a failing HRESULT.</summary>
    public static string Describe(int hResult)
        => Marshal.GetExceptionForHR(hResult)?.Message ?? $"HRESULT 0x{hResult:X8}";
}
