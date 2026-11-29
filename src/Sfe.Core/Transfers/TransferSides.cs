namespace Otools.Net.Sfe.Core.Transfers;

/// <summary>
/// The two sides of a transfer or a sync run: read from <see cref="Source"/>, written into <see cref="Target"/>.
/// </summary>
internal sealed record TransferSides(ITransferEndpoint Source, ITransferEndpoint Target);
