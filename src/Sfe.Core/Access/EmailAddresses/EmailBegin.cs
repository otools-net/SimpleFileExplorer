namespace Otools.Net.Sfe.Core.Access.EmailAddresses;

/// <summary>What became of an address given for confirmation (<see cref="EmailConfirmations.Begin"/>).</summary>
public enum EmailBegin
{
    /// <summary>The code is on its way.</summary>
    Sent,

    /// <summary>A code went less than <see cref="EmailConfirmations.Resend"/> ago (a mailbox is not flooded).</summary>
    TooSoon,

    /// <summary>E-mail is off, not set up, or its queue is full: nothing was sent.</summary>
    NotSent,
}
