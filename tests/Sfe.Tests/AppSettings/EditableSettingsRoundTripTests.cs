using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// <see cref="EditableSettings.ApplyTo"/> and <see cref="EditableSettings.From"/> carry every setting both ways: each
/// one is given a value of its own, unlike its default, written into options and read back.
/// </summary>
[TestClass]
public sealed class EditableSettingsRoundTripTests
{
    private int _next;
    private bool _flip;

    /// <summary>
    /// Bools and enums are flipped from the settings' defaults in one pass and kept in the other: a default of the
    /// options' that differs from the settings' can't hide one the round trip drops.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EverySettingGoesIntoTheOptionsAndComesBack(bool flip)
    {
        _flip = flip;
        var settings = new EditableSettings();
        Fill(settings);
        var options = new SfeOptions();

        settings.ApplyTo(options);
        var back = Values(EditableSettings.From(options));

        var lost = Values(settings).Except(back).ToList();
        Assert.IsEmpty(lost, $"Not carried both ways: {string.Join(", ", lost)}");
        Assert.HasCount(Values(settings).Count, back);
    }

    /// <summary>Every value of <paramref name="settings"/> as <c>path = value</c>.</summary>
    private static List<string> Values(EditableSettings settings)
    {
        var values = new List<string>();
        Flatten(JsonNode.Parse(JsonSerializer.Serialize(settings))!, "", values);
        return values;
    }

    private static void Flatten(JsonNode node, string path, List<string> values)
    {
        if (node is JsonObject json)
        {
            foreach (var (name, child) in json)
                Flatten(child ?? JsonValue.Create("null"), $"{path}.{name}", values);
        }
        else
        {
            values.Add($"{path.TrimStart('.')} = {node.ToJsonString()}");
        }
    }

    [TestMethod]
    public void TheOptionsDoNotShareListsWithTheSettings()
    {
        var settings = new EditableSettings();
        Fill(settings);
        var options = new SfeOptions();
        settings.ApplyTo(options);

        settings.Scan.IgnoredFiles.Add("changed later");
        options.KeepAlive.Folders.Add("changed later");

        CollectionAssert.DoesNotContain(options.Scan.IgnoredFiles, "changed later");
        CollectionAssert.DoesNotContain(EditableSettings.From(options).Scan.IgnoredFiles, "changed later");
        CollectionAssert.DoesNotContain(settings.KeepAlive.Folders, "changed later");
    }

    /// <summary>Gives every settable value of <paramref name="target"/> (and of what it holds) its own.</summary>
    private void Fill(object target)
    {
        foreach (var property in target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0)
                continue;
            var type = property.PropertyType;
            var current = property.GetValue(target);
            if (property.CanWrite && property.SetMethod!.IsPublic && ValueFor(type, current) is { } value)
                property.SetValue(target, value);
            else if (current is not null && type.IsClass && type != typeof(string) && current is not IEnumerable)
                Fill(current);
        }
    }

    private object? ValueFor(Type type, object? current)
    {
        var n = ++_next;
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        if (plain == typeof(bool))
            return (current as bool? ?? false) != _flip;
        if (plain == typeof(int))
            return 1000 + n;
        if (plain == typeof(long))
            return 100_000L + n;
        if (plain == typeof(double))
            return 0.5 + n;
        if (plain == typeof(string))
            return $"value {n}";
        if (plain.IsEnum)
        {
            var values = Enum.GetValues(plain).Cast<object>();
            return _flip ? values.Last(value => !value.Equals(current)) : current ?? values.First();
        }
        if (plain == typeof(List<string>))
            return new List<string> { $"item {n}" };
        return null;
    }
}
