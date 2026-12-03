namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>The code of the second step, with the ticket a right password gave.</summary>
public sealed record SecondStepInput(string? Ticket, string? Code);

/// <summary>A code typed back to confirm a second step being set up.</summary>
public sealed record SecondStepCode(string? Code);

/// <summary>Turning one's own second step off: the password and a code (or a recovery code).</summary>
public sealed record SecondStepOff(string? Password, string? Code);

/// <summary>Whether the account's second step is on, and how many recovery codes it has left.</summary>
public sealed record SecondStepStatus(bool On, int? RecoveryCodesLeft);

/// <summary>The recovery codes of a second step just turned on: shown once, only their hashes are kept.</summary>
public sealed record SecondStepConfirmed(IReadOnlyList<string> RecoveryCodes);
