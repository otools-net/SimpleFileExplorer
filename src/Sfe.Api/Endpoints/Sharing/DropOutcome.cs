namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>How a guest's upload through a drop link ended.</summary>
internal enum DropOutcome
{
    /// <summary>Taken.</summary>
    Done,

    /// <summary>The link, or this upload, answers nothing (one answer for every reason).</summary>
    Gone,

    /// <summary>Too many uploads at once, or a scan running: try again later.</summary>
    Busy,

    /// <summary>The link's total or number of files is reached.</summary>
    Full,

    /// <summary>The file is larger than the link takes.</summary>
    TooLarge,

    /// <summary>The name or the size can't be, or the file isn't fully sent.</summary>
    Invalid,

    /// <summary>The server has another offset: send from there.</summary>
    Elsewhere,

    /// <summary>The chunk didn't match its digest: send it again.</summary>
    Damaged,

    /// <summary>The server's drive has no room, or the file couldn't be saved.</summary>
    NoRoom,
}
