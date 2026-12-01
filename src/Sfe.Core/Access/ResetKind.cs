namespace Otools.Net.Sfe.Core.Access;

/// <summary>Who a <see cref="ResetCode"/> was made for: each kind keeps its own code per account.</summary>
public enum ResetKind
{
    /// <summary>
    /// A server administrator's recovery, the code shown on the server's console (<see cref="AccountRecovery"/>).
    /// </summary>
    Console,
}
