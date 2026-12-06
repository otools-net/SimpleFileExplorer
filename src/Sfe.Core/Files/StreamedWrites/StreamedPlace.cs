namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>How a file written from a stream takes its name (<see cref="StreamedPlacing.PlaceAsync"/>).</summary>
/// <param name="Actor">Who writes it.</param>
/// <param name="MayReplace">A file of that name there may be written over (else: <see cref="StreamedStatus.Exists"/>).
/// </param>
/// <param name="KeepVersion">The content written over is kept in the trash as a previous version (never for an empty
/// file).</param>
/// <param name="Modified">The date the file takes; null: now.</param>
public sealed record StreamedPlace(FileActor Actor, bool MayReplace, bool KeepVersion, DateTimeOffset? Modified);
