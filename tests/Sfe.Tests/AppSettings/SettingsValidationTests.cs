using System.Collections;
using System.Reflection;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Options.Viewing;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// What <see cref="SettingsService.Validate"/> answers, whole: every key and message (the first one kept when a key
/// fails twice) for settings wrong in every way, and nothing for the defaults and for the edges of each range.
/// </summary>
[TestClass]
public sealed class SettingsValidationTests
{
    [TestMethod]
    public void TheDefaultsAreValid()
    {
        Assert.IsEmpty(Errors(Defaults()));
    }

    [TestMethod]
    public void EveryNumberBelowItsRange()
    {
        var settings = Defaults();
        SetNumbers(settings, -1);

        AssertSame(Expected.Below, Errors(settings));
    }

    [TestMethod]
    public void EveryNumberAboveItsRange()
    {
        var settings = Defaults();
        SetNumbers(settings, int.MaxValue);

        AssertSame(Expected.Above, Errors(settings));
    }

    [TestMethod]
    public void TextsLinksFoldersAndChoicesThatAreWrong()
    {
        var settings = Defaults();
        settings.DataServer = "ftp://data.example.com/";
        settings.PublicAddress = "files.example.com";
        settings.Scan.IgnoredDirectories = ["a/b"];
        settings.Scan.IgnoredFiles = ["a\\b"];
        settings.Scan.ExcludedFolders = ["../out"];
        settings.Thumbnails.ExcludedFolders = ["../out"];
        settings.Trickplay.ExcludedFolders = ["../out"];
        settings.Trickplay.Folders = ["../out"];
        settings.FileTypes.Images = ["jpg", "a b"];
        settings.FileTypes.Videos = ["jpg"];
        settings.FileTypes.Audio = ["mp3"];
        settings.FileTypes.Text = ["mp3"];
        settings.Player.ExternalUrl = "javascript:alert(1)";
        settings.Player.ExternalName = new string('n', 51);
        settings.Streaming.Mode = (StreamingMode)99;
        settings.Streaming.MaxHeight = 100;
        settings.Editor.OutputFolder = "../" + new string('e', 100);
        settings.KeepAlive.Mode = (KeepAliveMode)99;
        settings.KeepAlive.Method = (KeepAliveMethod)99;
        settings.KeepAlive.Folders = [".sfe"];
        settings.Appearance.Theme = (Theme)99;
        settings.Browse.StartPage = (StartPage)99;
        settings.Browse.Dashboard = "cards; more";
        settings.Reading.Theme = "neon";
        settings.Reading.CustomFont = "\"Comic\"";
        settings.Reading.Code.Font = "comic";
        settings.Reading.Code.LineHeight = 1.23;
        settings.Reading.Prose.Width = 7;
        settings.Reading.Prose.Padding = 7;

        AssertSame(Expected.Texts, Errors(settings));
    }

    [TestMethod]
    public void TheEdgesOfTheRangesAreValid()
    {
        var settings = Defaults();
        settings.Browse.DefaultPageSize = settings.Browse.MaxPageSize = SettingsService.MaxPageSize;
        settings.Search.DefaultPageSize = settings.Search.MaxPageSize = 1;
        settings.Search.HistorySize = 0;
        settings.Scan.Parallelism = 64;
        settings.Thumbnails.Width = 32;
        settings.Thumbnails.MaxConcurrency = 32;
        settings.Trickplay.RecheckHours = 720;
        settings.Player.LinkLifetimeMinutes = SettingsService.MaxLinkLifetimeMinutes;
        settings.Streaming.MaxHeight = 0;
        settings.Files.Uploads.MaxFileSizeMegabytes = 1_073_741_823;
        settings.Tasks.LogRetentionDays = SettingsService.MaxRetentionDays;
        settings.Editor.OutputFolder = new string('e', SettingsService.MaxEditorFolderLength);

        Assert.IsEmpty(Errors(settings));
    }

    /// <summary>Equal answers, or the first line that differs (an error added, lost, moved or reworded).</summary>
    private static void AssertSame(string expected, string actual)
    {
        var wanted = expected.Split('\n');
        var got = actual.Split('\n');
        for (var i = 0; i < Math.Max(wanted.Length, got.Length); i++)
        {
            var line = (Wanted: wanted.ElementAtOrDefault(i), Got: got.ElementAtOrDefault(i));
            Assert.AreEqual(line.Wanted, line.Got, $"Line {i + 1}: wanted «{line.Wanted}», got «{line.Got}».");
        }
    }

    private static EditableSettings Defaults()
    {
        var options = new SfeOptions();
        options.FileTypes.ApplyDefaults(_ => false);
        return EditableSettings.From(options);
    }

    /// <summary>The errors as <c>key: message</c> lines, in the order the checks found them.</summary>
    private static string Errors(EditableSettings settings) =>
        string.Join(
            "\n",
            SettingsService.Validate(settings).Select(error => $"{error.Key}: {string.Join(" | ", error.Value)}")
        );

    /// <summary>Every whole number of the settings (and of what they hold) set to <paramref name="value"/>.</summary>
    private static void SetNumbers(object target, int value)
    {
        foreach (var property in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0)
                continue;
            var current = property.GetValue(target);
            if (property.PropertyType == typeof(int) && property.CanWrite)
                property.SetValue(target, value);
            else if (current is not null and not string and not IEnumerable && property.PropertyType.IsClass)
                SetNumbers(current, value);
        }
    }

    /// <summary>
    /// The answers of the code as it was when these tests were written: <c>SettingsValidation/*.txt</c> next to this
    /// file (lines read one by one: a Windows checkout's CRLF or Linux's LF).
    /// </summary>
    private static class Expected
    {
        public static string Below => Read("below.txt");
        public static string Above => Read("above.txt");
        public static string Texts => Read("texts.txt");

        private static string Read(string name) =>
            string.Join(
                "\n",
                File.ReadAllLines(Path.Combine(Path.GetDirectoryName(SourceFile())!, "SettingsValidation", name))
            );

        private static string SourceFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
    }
}
