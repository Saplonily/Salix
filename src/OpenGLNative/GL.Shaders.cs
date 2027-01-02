using System.Text;

namespace Salix.Graphics.OpenGL;

internal sealed unsafe partial class GL
{
    internal delegate* unmanaged<ShaderType, uint> CreateShader;
    internal delegate* unmanaged<uint, void> CompileShader;
    internal delegate* unmanaged<uint, void> DeleteShader;
    internal delegate* unmanaged<uint> CreateProgram;
    internal delegate* unmanaged<uint, uint, void> AttachShader;
    internal delegate* unmanaged<uint, uint, void> DetachShader;
    internal delegate* unmanaged<uint, void> LinkProgram;
    internal delegate* unmanaged<uint, uint, uint, void> UniformBlockBinding;
    private delegate* unmanaged<uint, void> _deleteProgram;
    private delegate* unmanaged<uint, int, byte**, int*, void> _shaderSource;
    private delegate* unmanaged<uint, ShaderParameterName, int*, void> _getShaderiv;
    private delegate* unmanaged<uint, ProgramParameter, int*, void> _getProgramiv;
    private delegate* unmanaged<uint, int, int*, byte*, void> _getShaderInfoLog;
    private delegate* unmanaged<uint, int, int*, byte*, void> _getProgramInfoLog;
    private delegate* unmanaged<uint, byte*, int> _getUniformLocation;
    private delegate* unmanaged<uint, byte*, uint> _getUniformBlockIndex;
    private delegate* unmanaged<int, int, void> _uniform1i;
    private delegate* unmanaged<int, float, void> _uniform1f;

    private void LoadShaders(Func<string, nint> load)
    {
        CreateShader = (delegate* unmanaged<ShaderType, uint>)load("glCreateShader");
        CompileShader = (delegate* unmanaged<uint, void>)load("glCompileShader");
        DeleteShader = (delegate* unmanaged<uint, void>)load("glDeleteShader");
        CreateProgram = (delegate* unmanaged<uint>)load("glCreateProgram");
        AttachShader = (delegate* unmanaged<uint, uint, void>)load("glAttachShader");
        DetachShader = (delegate* unmanaged<uint, uint, void>)load("glDetachShader");
        LinkProgram = (delegate* unmanaged<uint, void>)load("glLinkProgram");
        UniformBlockBinding = (delegate* unmanaged<uint, uint, uint, void>)load("glUniformBlockBinding");
        _deleteProgram = (delegate* unmanaged<uint, void>)load("glDeleteProgram");
        _shaderSource = (delegate* unmanaged<uint, int, byte**, int*, void>)load("glShaderSource");
        _getShaderiv = (delegate* unmanaged<uint, ShaderParameterName, int*, void>)load("glGetShaderiv");
        _getProgramiv = (delegate* unmanaged<uint, ProgramParameter, int*, void>)load("glGetProgramiv");
        _getShaderInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)load("glGetShaderInfoLog");
        _getProgramInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)load("glGetProgramInfoLog");
        _getUniformLocation = (delegate* unmanaged<uint, byte*, int>)load("glGetUniformLocation");
        _getUniformBlockIndex = (delegate* unmanaged<uint, byte*, uint>)load("glGetUniformBlockIndex");
        _uniform1i = (delegate* unmanaged<int, int, void>)load("glUniform1i");
        _uniform1f = (delegate* unmanaged<int, float, void>)load("glUniform1f");
    }

    internal void DeleteProgram(uint program) => _deleteProgram(program);

    internal void ShaderSource(uint shader, ReadOnlySpan<byte> source)
    {
        int length = source.Length;
        fixed (byte* bytes = source)
        {
            byte* pointer = bytes;
            _shaderSource(shader, 1, &pointer, &length);
        }
    }

    internal int GetShader(uint shader, ShaderParameterName property)
    {
        int value;
        _getShaderiv(shader, property, &value);
        return value;
    }

    internal int GetProgram(uint program, ProgramParameter property)
    {
        int value;
        _getProgramiv(program, property, &value);
        return value;
    }

    internal string GetShaderInfoLog(uint shader)
        => ReadLog(shader, GetShader(shader, ShaderParameterName.InfoLogLength), _getShaderInfoLog);

    internal string GetProgramInfoLog(uint program)
        => ReadLog(program, GetProgram(program, ProgramParameter.InfoLogLength), _getProgramInfoLog);

    private static string ReadLog(uint handle, int capacity, delegate* unmanaged<uint, int, int*, byte*, void> read)
    {
        if (capacity <= 1) return string.Empty;
        byte[] bytes = new byte[capacity];
        int length;
        fixed (byte* buffer = bytes) read(handle, capacity, &length, buffer);
        return Encoding.UTF8.GetString(bytes, 0, length);
    }

    internal int GetUniformLocation(uint program, string name)
    {
        fixed (byte* utf8 = Encoding.UTF8.GetBytes(name + '\0')) return _getUniformLocation(program, utf8);
    }

    internal uint GetUniformBlockIndex(uint program, string name)
    {
        fixed (byte* utf8 = Encoding.UTF8.GetBytes(name + '\0')) return _getUniformBlockIndex(program, utf8);
    }

    internal void Uniform1(int location, int value) => _uniform1i(location, value);
    internal void Uniform1(int location, float value) => _uniform1f(location, value);
}
