namespace Salix;

/// <summary>Thrown when a backend cannot be selected, initialized, or used.</summary>
public sealed class SalixBackendException : Exception
{
    public SalixBackendException(string message)
        : base(message)
    {
    }

    public SalixBackendException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
