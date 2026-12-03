using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>The folder a job's items go into (<see cref="FileJobs"/>).</summary>
/// <param name="Path">The folder, in the library.</param>
/// <param name="Full">The folder, full path.</param>
internal sealed record JobTarget(string Path, string Full);
