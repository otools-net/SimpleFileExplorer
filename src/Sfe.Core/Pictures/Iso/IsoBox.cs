namespace Otools.Net.Sfe.Core.Pictures.Iso;

/// <summary>A box found inside another one's bytes: its type and where its body is in them.</summary>
/// <param name="Type">The four-character type (<c>iloc</c>, <c>ipco</c>…).</param>
/// <param name="Start">Where the body starts, after the size and type.</param>
/// <param name="Length">The body's length.</param>
internal readonly record struct IsoBox(string Type, int Start, int Length)
{
    /// <summary>The body of this box in <paramref name="parent"/>, the bytes it was found in.</summary>
    public ReadOnlySpan<byte> Body(ReadOnlySpan<byte> parent) => parent.Slice(Start, Length);
}
