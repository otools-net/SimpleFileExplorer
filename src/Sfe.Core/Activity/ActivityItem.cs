namespace Otools.Net.Sfe.Core.Activity;

/// <summary>One item an operation touched, as <see cref="ActivityRecorder.Items"/> takes it.</summary>
/// <param name="Full">Its full path now (where it was, for a delete).</param>
/// <param name="IsFolder">It is a folder.</param>
/// <param name="From">Its full path before (moves and copies: the source); null otherwise.</param>
public readonly record struct ActivityItem(string Full, bool IsFolder, string? From = null);
