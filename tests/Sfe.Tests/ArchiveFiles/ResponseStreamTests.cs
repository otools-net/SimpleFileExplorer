using System.Buffers;
using System.IO.Pipelines;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// The response as the zip writer's stream (<see cref="ArchiveEndpoints.ResponseStream"/>): writes reach the response,
/// and a write or flush given no token of its own stops with the request.
/// </summary>
[TestClass]
public sealed class ResponseStreamTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task WritesReachTheResponse()
    {
        var pipe = new Pipe();
        await using var stream = new ArchiveEndpoints.ResponseStream(pipe.Writer, CancellationToken.None);

        await stream.WriteAsync(new byte[] { 1, 2, 3 }, TestContext.CancellationToken);
        await pipe.Writer.CompleteAsync();

        var read = await pipe.Reader.ReadAtLeastAsync(3, TestContext.CancellationToken);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, read.Buffer.ToArray());
    }

    [TestMethod]
    public async Task AWriteWithoutItsOwnTokenStopsWhenTheRequestIsAborted()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        await using var stream = new ArchiveEndpoints.ResponseStream(new Pipe().Writer, aborted.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(() => stream.WriteAsync(new byte[] { 1 }).AsTask());
        await Assert.ThrowsAsync<OperationCanceledException>(() => stream.FlushAsync(CancellationToken.None));
    }
}
