namespace Salix;

/// <summary>Clear color.</summary>
public readonly record struct ClearColor(float Red, float Green, float Blue, float Alpha)
{
    public static ClearColor Transparent => default;
}

