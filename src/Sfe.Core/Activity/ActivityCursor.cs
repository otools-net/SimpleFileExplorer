using System.Globalization;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// Where a page of the activity goes on: before the line of time <paramref name="At"/> (UTC) and number
/// <paramref name="Id"/>. Told to the client as <c>{milliseconds since 1970}-{id}</c>.
/// </summary>
public readonly record struct ActivityCursor(DateTime At, long Id)
{
    /// <summary>The cursor <paramref name="text"/> names; null when it names none.</summary>
    public static ActivityCursor? Parse(string? text)
    {
        if (text?.Split('-') is not [var time, var id])
            return null;
        if (
            !long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds)
            || !long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
        )
        {
            return null;
        }
        return new ActivityCursor(DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime, number);
    }

    /// <inheritdoc/>
    public override string ToString() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{new DateTimeOffset(DateTime.SpecifyKind(At, DateTimeKind.Utc)).ToUnixTimeMilliseconds()}-{Id}"
        );
}
