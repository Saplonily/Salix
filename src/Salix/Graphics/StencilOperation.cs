namespace Salix;

/// <summary>Operation applied to the stored stencil value.</summary>
public enum StencilOperation
{
    Keep,
    Zero,
    Replace,
    IncrementClamp,
    DecrementClamp,
    Invert,
    IncrementWrap,
    DecrementWrap
}

