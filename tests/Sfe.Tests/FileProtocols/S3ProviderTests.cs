using System.Net;
using System.Text.Json;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Connections.S3;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="S3Provider"/>'s sign-in against <see cref="FakeS3"/> (what is checked before any call, what the service
/// refuses, what is kept), the signature against AWS's documented example, how buckets are addressed, and the
/// service's errors as SFE's.
/// </summary>
[TestClass]
public sealed class S3ProviderTests
{
    private readonly FakeS3 _s3 = new();
    private string _spools = null!;
    private S3Provider _provider = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _spools = Path.Combine(Path.GetTempPath(), $"sfe-spools-{Guid.NewGuid():N}");
        _provider = new S3Provider(new OutboundPolicy(() => _s3), new SpooledUploads(_spools), TimeProvider.System);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _s3.Dispose();
        if (Directory.Exists(_spools))
            Directory.Delete(_spools, true);
    }

    [TestMethod]
    public async Task ASignInListsTheBucketAndKeepsWhatWasTyped()
    {
        var method = _provider.SignInMethods(new ConnectionOptions()).Single();

        var grant = (await _provider.BeginSignInAsync(Start(), Token)).Grant!;

        Assert.AreEqual(SignInKind.Password, method.Kind);
        CollectionAssert.AreEqual(
            new[] { "address", "region", "bucket", "accessKey", "secretKey" },
            method.Fields.Select(f => f.Id).ToArray()
        );
        Assert.AreEqual(SignInFieldType.Secret, method.Fields[^1].Type);
        Assert.AreEqual(("media on s3.example", "s3.example/media"), (grant.Account, grant.AccountId));
        var kept = JsonDocument.Parse(grant.Credentials).RootElement;
        Assert.AreEqual(FakeS3.Endpoint, kept.GetProperty("endpoint").GetString());
        Assert.AreEqual(FakeS3.SecretKey, kept.GetProperty("secretKey").GetString());
        var sent = _s3.Requests.Single();
        Assert.AreEqual("https://s3.example/media/?list-type=2&max-keys=1", sent.RequestUri!.AbsoluteUri);
        var authorization = sent.Headers.GetValues("Authorization").Single();
        Assert.DoesNotContain(FakeS3.SecretKey, authorization);
        StringAssert.Contains(authorization, "SignedHeaders=host;x-amz-content-sha256;x-amz-date");
    }

    [TestMethod]
    [DataRow("address", "http://s3.example", "starting with https://")]
    [DataRow("address", "https://s3.example/folder", "without a folder")]
    [DataRow("address", "https://key:secret@s3.example", "without a folder")]
    [DataRow("region", "", "Type the region")]
    [DataRow("region", "eu west", "Type the region")]
    [DataRow("bucket", "my/bucket", "the bucket's name")]
    [DataRow("accessKey", " ", "access key ID")]
    [DataRow("secretKey", "", "access key ID")]
    public async Task WhatWasTypedIsCheckedBeforeAnyCall(string field, string value, string said)
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start((field, value)), Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        StringAssert.Contains(refused.Message, said);
        Assert.IsEmpty(_s3.Requests);
    }

    [TestMethod]
    [DataRow("accessKey", "AKIDOTHER", "refused the access key ID or the secret access key")]
    [DataRow("bucket", "other", "no bucket of that name")]
    [DataRow("region", "us-east-1", "in the region test-1. Type that region")]
    public async Task WhatTheServiceRefusesIsSaidAsWhatToChange(string field, string value, string said)
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start((field, value)), Token)
        );

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        StringAssert.Contains(refused.Message, said);
    }

    [TestMethod]
    public async Task ThisComputerAndItsNetworkAreNotCalledUnlessAllowed()
    {
        var provider = new S3Provider(new OutboundPolicy(), new SpooledUploads(_spools), TimeProvider.System);

        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            provider.BeginSignInAsync(Start(("address", "https://127.0.0.1:9000")), Token)
        );
        var rule = S3Provider.RuleOf(new ConnectionOptions { AllowPrivateAddresses = true, AllowedHosts = ["*.lan"] });

        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        StringAssert.Contains(refused.Message, "this computer or its network");
        Assert.IsTrue(rule is { Hosts.Count: 0, PrivateAddresses: true });
        Assert.IsFalse(rule.Allows(new Uri("https://minio.example/")));
        Assert.IsTrue(rule.Allows(new Uri("https://minio.lan/")));
    }

    [TestMethod]
    public void TheSignatureIsAwssDocumentedExample()
    {
        // AWS's documentation of Signature Version 4 for S3, "GET Object" with a range.
        var credentials = new S3Credentials(
            "https://s3.amazonaws.com",
            "us-east-1",
            "examplebucket",
            "AKIAIOSFODNN7EXAMPLE",
            "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY"
        );
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(credentials.BucketAddress, "test.txt"));
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 9);

        S3Signer.Sign(
            request,
            credentials,
            S3Signer.EmptyPayload,
            new DateTimeOffset(2013, 5, 24, 0, 0, 0, TimeSpan.Zero)
        );

        Assert.AreEqual("https://examplebucket.s3.amazonaws.com/test.txt", request.RequestUri!.AbsoluteUri);
        Assert.AreEqual(
            "AWS4-HMAC-SHA256 Credential=AKIAIOSFODNN7EXAMPLE/20130524/us-east-1/s3/aws4_request, "
                + "SignedHeaders=host;range;x-amz-content-sha256;x-amz-date, "
                + "Signature=f0e8bdb87c964420e857bd35b5d6ed310bd44f0170aba48dd91039c6036bdb41",
            request.Headers.GetValues("Authorization").Single()
        );
    }

    [TestMethod]
    [DataRow("https://s3.eu-west-3.amazonaws.com", "photos", "https://photos.s3.eu-west-3.amazonaws.com/")]
    [DataRow("https://s3.eu-west-3.amazonaws.com", "my.photos", "https://s3.eu-west-3.amazonaws.com/my.photos/")]
    [DataRow("https://s3.us-west-004.backblazeb2.com", "photos", "https://s3.us-west-004.backblazeb2.com/photos/")]
    [DataRow("https://nas.lan:9000", "Photos_1", "https://nas.lan:9000/Photos_1/")]
    public void BucketsAreInTheHostOnAwsOnlyAndInThePathElsewhere(string endpoint, string bucket, string address)
    {
        var credentials = new S3Credentials(endpoint, "r", bucket, "k", "s");

        Assert.AreEqual(address, credentials.BucketAddress.AbsoluteUri);
    }

    [TestMethod]
    [DataRow(HttpStatusCode.Forbidden, "SignatureDoesNotMatch", RemoteErrorKind.CredentialsEnded)]
    [DataRow(HttpStatusCode.Forbidden, "AccessDenied", RemoteErrorKind.Refused)]
    [DataRow(HttpStatusCode.ServiceUnavailable, "SlowDown", RemoteErrorKind.RateLimited)]
    [DataRow(HttpStatusCode.InternalServerError, "InternalError", RemoteErrorKind.Unavailable)]
    [DataRow(HttpStatusCode.BadRequest, "EntityTooLarge", RemoteErrorKind.TooLarge)]
    [DataRow(HttpStatusCode.MovedPermanently, "PermanentRedirect", RemoteErrorKind.Refused)]
    [DataRow(HttpStatusCode.NotImplemented, "NotImplemented", RemoteErrorKind.NotSupported)]
    public async Task TheServicesErrorsAreSfes(HttpStatusCode status, string code, RemoteErrorKind kind)
    {
        _s3.File("a.txt", "a");
        _s3.Failures["a.txt"] = () =>
        {
            var failure = FakeS3.Error(status, code);
            failure.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
            return failure;
        };
        await using var storage = _provider.Open(FakeS3.Credentials(), "", new ConnectionOptions());

        var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.OpenReadAsync("a.txt", null, Token)
        );

        Assert.AreEqual(kind, error.Kind);
        Assert.AreEqual($"({(int)status} {code}).", error.Message[error.Message.IndexOf('(')..]);
        if (kind == RemoteErrorKind.RateLimited)
            Assert.AreEqual(TimeSpan.FromSeconds(7), error.RetryAfter);
    }

    [TestMethod]
    public async Task AnUnreadableSignInIsOneToRenew()
    {
        var error = await Assert.ThrowsExactlyAsync<RemoteStorageException>(async () =>
        {
            await using var storage = _provider.Open("not json", "", new ConnectionOptions());
        });

        Assert.AreEqual(RemoteErrorKind.CredentialsEnded, error.Kind);
    }

    private static SignInStart Start(params (string Field, string Value)[] changed)
    {
        var fields = new Dictionary<string, string>
        {
            ["address"] = FakeS3.Endpoint,
            ["region"] = FakeS3.Region,
            ["bucket"] = FakeS3.Bucket,
            ["accessKey"] = FakeS3.AccessKey,
            ["secretKey"] = FakeS3.SecretKey,
        };
        foreach (var (field, value) in changed)
            fields[field] = value;
        return new SignInStart(SignInKind.Password, new ConnectionOptions(), null, "state", fields);
    }
}
