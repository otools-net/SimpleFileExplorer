namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// A sign-in with the provider, or its test, that cannot go on: <see cref="Error"/> for the visitor, the message for
/// the log and the administrators' Test (never a token, a code or the secret).
/// </summary>
public sealed class SingleSignOnException(SingleSignOnError error, string message, Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>What the visitor is told.</summary>
    public SingleSignOnError Error { get; } = error;
}
