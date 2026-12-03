using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Settings.Models;
using static Otools.Net.Sfe.Core.Settings.SettingsService;

namespace Otools.Net.Sfe.Core.Settings.Validation;

/// <summary>
/// The checks of what people view, play and read (<see cref="SettingsValidation"/>): thumbnails, trickplay, the
/// player and the conversion of videos, the appearance, the reading settings.
/// </summary>
internal static class ViewingChecks
{
    internal static void Thumbnails(EditableSettings s, SettingErrors errors)
    {
        errors.Range(s.Thumbnails.Width, 32, 4096, "thumbnails.width", "The thumbnail width");
        errors.Range(
            s.Thumbnails.LargeImageKilobytes,
            0,
            MaxLargeImageKilobytes,
            "thumbnails.largeImageKilobytes",
            "The large image size"
        );
        errors.Range(s.Thumbnails.VideoSeekSeconds, 0, 3600, "thumbnails.videoSeekSeconds", "The video position");
        errors.Range(s.Thumbnails.MaxConcurrency, 1, 32, "thumbnails.maxConcurrency", "Thumbnails rendered at once");
        errors.Range(s.Thumbnails.TimeoutSeconds, 1, 600, "thumbnails.timeoutSeconds", "The time limit");
    }

    internal static void Trickplay(EditableSettings s, SettingErrors errors)
    {
        var outside = s.Trickplay.Folders.FirstOrDefault(f => LibraryPaths.NormalizeRelative(f) is null);
        errors.Check(
            outside is null,
            "trickplay.folders",
            $"“{outside}” is not a folder of the library: enter paths relative to the library, like Movies/Series."
        );
        errors.Range(s.Trickplay.IntervalSeconds, 1, 600, "trickplay.intervalSeconds", "The interval");
        errors.Range(s.Trickplay.Width, 64, 1280, "trickplay.width", "The frame width");
        errors.Range(s.Trickplay.Columns, 1, 20, "trickplay.columns", "Columns");
        errors.Range(s.Trickplay.Rows, 1, 20, "trickplay.rows", "Rows");
        errors.Range(s.Trickplay.Parallelism, 1, 16, "trickplay.parallelism", "Videos processed at once");
        errors.Range(s.Trickplay.TimeoutMinutes, 1, 1440, "trickplay.timeoutMinutes", "The time limit");
        errors.Range(s.Trickplay.RecheckHours, 0, 720, "trickplay.recheckHours", "The time between checks");
    }

    /// <summary>The sidebar's tags, the player and the conversion of videos.</summary>
    internal static void Playback(EditableSettings s, SettingErrors errors)
    {
        errors.Range(s.Tags.SidebarCount, 1, 20, "tags.sidebarCount", "Tags per section");
        errors.Range(s.Player.SeekSeconds, 1, 600, "player.seekSeconds", "The jump");
        errors.Check(
            s.Player.ExternalUrl is null
                || (
                    s.Player.ExternalUrl.Length <= MaxExternalUrlLength
                    && PlayerOptions.IsAllowedExternalUrl(s.Player.ExternalUrl)
                ),
            "player.externalUrl",
            $"Enter a link starting with the player's scheme, like vlc://{{url}} (at most {MaxExternalUrlLength} "
                + $"characters), or leave it empty."
        );
        errors.Range(
            s.Player.LinkLifetimeMinutes,
            1,
            MaxLinkLifetimeMinutes,
            "player.linkLifetimeMinutes",
            "The link lifetime"
        );
        errors.Check(
            s.Player.ExternalName is null || s.Player.ExternalName.Length <= 50,
            "player.externalName",
            "The name can be at most 50 characters."
        );
        errors.Check(
            Enum.IsDefined(s.Streaming.Mode),
            "streaming.mode",
            "Choose when videos are converted from the list."
        );
        errors.Range(s.Streaming.MaxStreams, 1, MaxStreams, "streaming.maxStreams", "Videos converted at once");
        errors.Range(s.Streaming.Quality, MinStreamQuality, MaxStreamQuality, "streaming.quality", "The quality");
        errors.Check(
            s.Streaming.MaxHeight == 0 || s.Streaming.MaxHeight is >= MinStreamHeight and <= MaxStreamHeight,
            "streaming.maxHeight",
            $"The largest height must be between {MinStreamHeight} and {MaxStreamHeight} pixels, "
                + $"or 0 to keep the video's."
        );
    }

    /// <summary>The theme, the start page and the dashboard's layout.</summary>
    internal static void Appearance(EditableSettings s, SettingErrors errors)
    {
        errors.Check(Enum.IsDefined(s.Appearance.Theme), "appearance.theme", "Choose a theme from the list.");
        errors.Check(Enum.IsDefined(s.Browse.StartPage), "browse.startPage", "Choose a start page from the list.");
        errors.Check(
            s.Browse.Dashboard.Length <= MaxDashboardLength
                && s.Browse.Dashboard.All(c => char.IsAsciiLetterOrDigit(c) || c is ',' or '|'),
            "browse.dashboard",
            "Arrange the dashboard from its page: a layout is card names separated by commas, columns by “|”."
        );
    }

    internal static void Reading(EditableSettings s, SettingErrors errors)
    {
        errors.Check(
            s.Reading.Theme is { } readerTheme && ReadingOptions.Themes.Contains(readerTheme),
            "reading.theme",
            "Choose colours from the list."
        );
        errors.Check(
            s.Reading.CustomFont.Length <= MaxCustomFontLength
                && s.Reading.CustomFont.IndexOfAny(['"', '\\', ';', '{', '}', '<', '>']) < 0,
            "reading.customFont",
            $"Enter a font's name (at most {MaxCustomFontLength} characters, without quotes or brackets)."
        );
        foreach (var (profile, key) in new[] { (s.Reading.Code, "reading.code"), (s.Reading.Prose, "reading.prose") })
            ReadingProfile(profile, key, errors);
    }

    private static void ReadingProfile(ReadingProfileOptions profile, string key, SettingErrors errors)
    {
        errors.Check(
            profile.Font is { } font && ReadingProfileOptions.Fonts.Contains(font),
            $"{key}.font",
            "Choose a font from the list."
        );
        errors.Range(
            profile.Size,
            ReadingProfileOptions.MinSize,
            ReadingProfileOptions.MaxSize,
            $"{key}.size",
            "The text size"
        );
        errors.Check(
            ReadingProfileOptions.LineHeights.Any(height => Math.Abs(height - profile.LineHeight) < 0.001),
            $"{key}.lineHeight",
            "Choose a line height from the list."
        );
        errors.Check(
            ReadingProfileOptions.Widths.Contains(profile.Width),
            $"{key}.width",
            "Choose a width from the list."
        );
        errors.Check(
            ReadingProfileOptions.Paddings.Contains(profile.Padding),
            $"{key}.padding",
            "Choose margins from the list."
        );
    }
}
