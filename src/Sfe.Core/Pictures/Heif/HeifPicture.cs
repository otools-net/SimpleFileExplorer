using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>
/// The primary picture of a HEIF file, as SFE has ffmpeg decode it: one HEVC picture, or the tiles of a grid put
/// together (row by row) and cropped to the grid's size; then turned and mirrored as the file says.
/// </summary>
/// <param name="Width">The coded width: the picture's, or the grid's output width.</param>
/// <param name="Height">The coded height.</param>
/// <param name="Tiles">The HEVC pictures, one for a plain picture, rows × columns for a grid.</param>
/// <param name="Columns">The grid's columns; 0 for a plain picture.</param>
/// <param name="Turns">The ffmpeg filters turning and mirroring it, in order (<see cref="PictureTurns"/>).</param>
internal sealed record HeifPicture(
    int Width,
    int Height,
    IReadOnlyList<HeifTile> Tiles,
    int Columns,
    IReadOnlyList<string> Turns
)
{
    /// <summary>The size as shown: the sides swapped by a quarter turn.</summary>
    public PixelSize Shown => PictureTurns.SwapSides(Turns) ? new(Height, Width) : new(Width, Height);

    /// <summary>
    /// The ffmpeg filters making the picture of the decoded tiles: <c>tile</c> and <c>crop</c> for a grid, then the
    /// turns; empty for an upright plain picture.
    /// </summary>
    public IReadOnlyList<string> Filters =>
        Columns > 0 ? [$"tile={Columns}x{Tiles.Count / Columns}", $"crop={Width}:{Height}:0:0", .. Turns] : Turns;

    /// <summary>The bytes of every tile's coded data.</summary>
    public long CodedLength => Tiles.Sum(tile => tile.Location.Length);
}
