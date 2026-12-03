namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>What the rights page shows of a right: a part of a <see cref="RightDefinition"/>.</summary>
/// <param name="Area">The heading the right is listed under.</param>
/// <param name="Title">The right's name.</param>
/// <param name="Description">What the right lets someone do, in a sentence or two.</param>
internal sealed record RightTexts(string Area, string Title, string Description);
