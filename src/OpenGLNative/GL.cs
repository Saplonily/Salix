using System.Runtime.InteropServices;

namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    private readonly delegate* unmanaged<GLEnum, int*, void> _getIntegerv;
    private readonly delegate* unmanaged<GLEnum, float*, void> _getFloatv;
    private delegate* unmanaged<GLEnum, InternalFormat, GLEnum, int, int*, void> _getInternalformativ;
    private delegate* unmanaged<EnableCap, uint, void> _enablei;
    private delegate* unmanaged<EnableCap, uint, void> _disablei;
    private delegate* unmanaged<uint, BlendingFactor, BlendingFactor, BlendingFactor, BlendingFactor, void> _blendFuncSeparatei;
    private delegate* unmanaged<uint, BlendEquation, BlendEquation, void> _blendEquationSeparatei;

    internal GL(Func<string, nint> resolve)
    {
        nint Load(string name)
        {
            nint address = resolve(name);
            if (address == 0) throw new SalixBackendException(SR.EntryPointMissing(name));
            return address;
        }

        _getIntegerv = (delegate* unmanaged<GLEnum, int*, void>)Load("glGetIntegerv");
        _getFloatv = (delegate* unmanaged<GLEnum, float*, void>)Load("glGetFloatv");
        int version = GetInteger(GLEnum.MajorVersion) * 10 + GetInteger(GLEnum.MinorVersion);
        ValidateVersion(version, Load);
        var getStringi = (delegate* unmanaged<GLEnum, uint, byte*>)Load("glGetStringi");
        int count = GetInteger(GLEnum.NumExtensions);
        HashSet<string> extensions = new(count, StringComparer.Ordinal);
        for (uint i = 0; i < count; i++)
            extensions.Add(Marshal.PtrToStringUTF8((nint)getStringi(GLEnum.Extensions, i))!);

        LoadCommands(Load);
        LoadShaders(Load);
        LoadProfile(Load, version, extensions);
    }

    partial void ValidateVersion(int version, Func<string, nint> load);

    internal int GetInteger(GLEnum name)
    {
        int value;
        _getIntegerv(name, &value);
        return value;
    }

    internal float GetFloat(GLEnum name)
    {
        float value;
        _getFloatv(name, &value);
        return value;
    }

    private void LoadInternalFormatQuery(Func<string, nint> load)
        => _getInternalformativ = (delegate* unmanaged<GLEnum, InternalFormat, GLEnum, int, int*, void>)load("glGetInternalformativ");

    internal int GetInternalFormat(GLEnum target, InternalFormat format, GLEnum property)
    {
        int value;
        _getInternalformativ(target, format, property, 1, &value);
        return value;
    }

    internal bool SupportsSampleCount(GLEnum target, InternalFormat format, int samples)
    {
        int count = GetInternalFormat(target, format, GLEnum.NumSampleCounts);
        if (count == 0) return false;
        Span<int> counts = stackalloc int[count];
        fixed (int* pointer = counts)
            _getInternalformativ(target, format, GLEnum.Samples, count, pointer);
        return counts.Contains(samples);
    }

    internal bool SupportsIndependentBlend => _blendFuncSeparatei != null;

    private void LoadIndexedBlend(Func<string, nint> load, string suffix)
    {
        _enablei = (delegate* unmanaged<EnableCap, uint, void>)load("glEnablei" + suffix);
        _disablei = (delegate* unmanaged<EnableCap, uint, void>)load("glDisablei" + suffix);
        _blendFuncSeparatei = (delegate* unmanaged<uint, BlendingFactor, BlendingFactor, BlendingFactor, BlendingFactor, void>)load("glBlendFuncSeparatei" + suffix);
        _blendEquationSeparatei = (delegate* unmanaged<uint, BlendEquation, BlendEquation, void>)load("glBlendEquationSeparatei" + suffix);
    }

    internal void Enable(EnableCap cap, uint index) => _enablei(cap, index);
    internal void Disable(EnableCap cap, uint index) => _disablei(cap, index);
    internal void BlendFuncSeparate(uint index, BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        => _blendFuncSeparatei(index, srcRgb, dstRgb, srcAlpha, dstAlpha);
    internal void BlendEquationSeparate(uint index, BlendEquation rgb, BlendEquation alpha) => _blendEquationSeparatei(index, rgb, alpha);
}
