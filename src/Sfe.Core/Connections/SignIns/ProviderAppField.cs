using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Connections.SignIns;

/// <summary>A setting of a provider's app (<see cref="ProviderApp"/>): text, empty when not typed.</summary>
/// <param name="Id">Its last part, camel case (<c>appKey</c>): <c>connections.dropbox.appKey</c>.</param>
/// <param name="Label">For the setup page and the wizard, in UK English.</param>
/// <param name="Hint">The effect, a sentence or two (agents/docs/development/ui-texts.md).</param>
/// <param name="Pattern">What a value typed must match, whole.</param>
/// <param name="Error">What is said of a value that does not.</param>
public sealed record ProviderAppField(
    string Id,
    string Label,
    string Hint,
    [StringSyntax(StringSyntaxAttribute.Regex)] string Pattern,
    string Error
)
{
    /// <summary>The value matches <see cref="Pattern"/>, whole.</summary>
    public bool Accepts(string value) =>
        Regex.IsMatch(value, $"^(?:{Pattern})$", RegexOptions.None, TimeSpan.FromMilliseconds(100));
}
