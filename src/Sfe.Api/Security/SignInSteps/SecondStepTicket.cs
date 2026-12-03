namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>What a right password of an account with a second step leaves to finish the sign-in.</summary>
public sealed record SecondStepTicket(int UserId, string Stamp, bool Remember, string? Device, bool PasswordWeak);
