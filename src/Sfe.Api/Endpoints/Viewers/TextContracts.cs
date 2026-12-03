using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// What the caller may do with a text file (from the server: the client's own idea is optimistic in searches).
/// </summary>
/// <param name="Overwrite">Save over it: may delete it (to the trash, or for good in a space that always deletes for
/// good) and create files in its folder, as move/copy's Replace.</param>
/// <param name="SaveCopy">Save a copy in its folder (<c>files.createFiles</c> there).</param>
/// <param name="Download">Download the edited text (<c>files.download</c>).</param>
/// <param name="Permanent">The space deletes for good: no previous version is kept in the trash.</param>
public sealed record TextAccess(bool Overwrite, bool SaveCopy, bool Download, bool Permanent);

/// <summary>A text file read whole for the editor.</summary>
/// <param name="Text">The content, line endings as they are in the file.</param>
/// <param name="Encoding">How it was read: <c>utf-8</c>, <c>utf-8-bom</c>, <c>utf-16le</c>, <c>utf-16be</c>,
/// <c>windows-1252</c>.</param>
/// <param name="LineEnding"><c>lf</c>, <c>crlf</c>, <c>cr</c> or <c>mixed</c>.</param>
/// <param name="Version">The content's version (also the ETag): what a save will say it changes.</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Modified">Its last modification time (UTC).</param>
/// <param name="Access">What the caller may do with it.</param>
/// <param name="SaveLineEnding">What a save writes: the line ending, or the most used one of a file that mixes
/// them.</param>
public sealed record TextFile(
    string Text,
    string Encoding,
    string LineEnding,
    string Version,
    long Size,
    DateTime Modified,
    TextAccess? Access = null,
    string? SaveLineEnding = null
);

/// <summary>The version of a text file now, to tell whether it changed.</summary>
/// <param name="Version">Null for a file larger than can be read whole (it is read in parts).</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Modified">Its last modification time (UTC).</param>
public sealed record TextVersion(string? Version, long Size, DateTime Modified);

/// <summary>A text saved over its file.</summary>
/// <param name="Text">The new content.</param>
/// <param name="Encoding">How to write it (as <see cref="TextFile.Encoding"/> names them).</param>
/// <param name="LineEnding">The line ending to write: <c>lf</c>, <c>crlf</c> or <c>cr</c>.</param>
/// <param name="Session">The editing session (letters, digits, dashes; made by the client when the editor opens): the
/// previous version is kept in the trash at its first save only.</param>
public sealed record SaveTextRequest(string? Text, string? Encoding, string? LineEnding, string? Session);

/// <summary>A text saved.</summary>
/// <param name="Version">The new version (also the ETag).</param>
/// <param name="Size">The file's size in bytes.</param>
/// <param name="Modified">Its last modification time (UTC).</param>
/// <param name="TrashId">The previous version's trash entry, when this save kept one.</param>
public sealed record SavedText(string Version, long Size, DateTime Modified, int? TrashId);

/// <param name="Path">The video a subtitle file belongs to (root-relative), or null when there is none the caller
/// sees.</param>
public sealed record SubtitleVideo(string? Path);

/// <summary>A text saved as a new file.</summary>
/// <param name="Path">The folder the copy goes in.</param>
/// <param name="Name">The new file's name.</param>
/// <param name="Text">Its content.</param>
/// <param name="Encoding">How to write it (as <see cref="TextFile.Encoding"/> names them).</param>
/// <param name="LineEnding">The line ending to write: <c>lf</c>, <c>crlf</c> or <c>cr</c>.</param>
public sealed record CopyTextRequest(string? Path, string? Name, string? Text, string? Encoding, string? LineEnding);

/// <summary>A part of a text file (<c>GET api/files/text/part</c>).</summary>
public sealed record TextPartQuery(
    [FromQuery(Name = "path")] string? Path,
    [FromQuery(Name = "offset")] long? Offset,
    [FromQuery(Name = "length")] int? Length,
    [FromQuery(Name = "encoding")] string? Encoding
);
