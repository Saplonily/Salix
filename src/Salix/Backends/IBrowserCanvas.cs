namespace Salix;

/// <summary>Window feature identifying the page-owned canvas used for input and presentation.</summary>
public interface IBrowserCanvas
{
    /// <summary>The element ID, without a leading '#'. It must identify the same canvas throughout the session.</summary>
    string CanvasId { get; }
}
