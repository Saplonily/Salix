namespace Salix;

/// <summary>The ordered attachment layout of a framebuffer, independent of its dimensions and device.</summary>
public sealed record FramebufferFormat
{
    private readonly AttachmentFormat[] _attachments;
    private readonly int _hashCode;

    public FramebufferFormat(params ReadOnlySpan<AttachmentFormat> attachments)
    {
        if (attachments.IsEmpty)
        {
            throw new ArgumentException(SR.FramebufferAttachmentRequired, nameof(attachments));
        }

        _attachments = attachments.ToArray();
        HashCode hash = new();
        foreach (ref AttachmentFormat attachment in _attachments.AsSpan())
        {
            if (attachment.Samples == 0)
            {
                attachment = attachment with { Samples = TextureSamples.Samples1 };
            }
            hash.Add(attachment);
        }
        _hashCode = hash.ToHashCode();
    }

    public ReadOnlySpan<AttachmentFormat> Attachments => _attachments;

    public bool Equals(FramebufferFormat? other) => ReferenceEquals(this, other) ||
        (other is not null && _hashCode == other._hashCode && Attachments.SequenceEqual(other.Attachments));

    public override int GetHashCode() => _hashCode;

    public override string ToString() => string.Join(", ", _attachments);
}

