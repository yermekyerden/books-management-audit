using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using BooksManagement.Audit.Auditing;
using BooksManagement.Audit.Infrastructure.S3;
using NSubstitute;

namespace BooksManagement.Audit.UnitTests.Infrastructure.S3;

public sealed class S3AuditStorageTests
{
    private const string BucketName = "test-audit-bucket";

    private readonly IAmazonS3 _client = Substitute.For<IAmazonS3>();
    private readonly S3AuditStorage _storage;

    public S3AuditStorageTests()
    {
        _storage = new S3AuditStorage(_client, BucketName);
    }

    [Fact]
    public async Task StoreAsync_WhenEventIsNew_StoresOriginalMessage()
    {
        var eventId = Guid.CreateVersion7();
        var body = $$"""{"eventId":"{{eventId}}"}""";
        var message = new AuditMessage(eventId, body);

        using var cancellation = new CancellationTokenSource();

        var requests = new List<PutObjectRequest>();

        _client
            .PutObjectAsync(Arg.Do<PutObjectRequest>(requests.Add), cancellation.Token)
            .Returns(new PutObjectResponse());

        var result = await _storage.StoreAsync(message, cancellation.Token);

        Assert.Equal(AuditStorageResult.Stored, result);

        var request = Assert.Single(requests);

        Assert.Equal(BucketName, request.BucketName);
        Assert.Equal($"audit/{eventId:D}.json", request.Key);
        Assert.Equal(body, request.ContentBody);
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal("*", request.IfNoneMatch);
    }

    [Fact]
    public async Task StoreAsync_WhenEventAlreadyExists_ReturnsAlreadyStored()
    {
        var eventId = Guid.CreateVersion7();
        var message = new AuditMessage(eventId, $$"""{"eventId":"{{eventId}}"}""");

        var exception = new AmazonS3Exception("Object already exists.")
        {
            StatusCode = HttpStatusCode.PreconditionFailed,
        };

        _client
            .PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PutObjectResponse>(exception));

        var result = await _storage.StoreAsync(message, CancellationToken.None);

        Assert.Equal(AuditStorageResult.AlreadyStored, result);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task StoreAsync_WhenUnexpectedS3ErrorOccurs_PropagatesException(
        HttpStatusCode statusCode
    )
    {
        var eventId = Guid.CreateVersion7();
        var message = new AuditMessage(eventId, $$"""{"eventId":"{{eventId}}"}""");

        var exception = new AmazonS3Exception("Storage operation failed.")
        {
            StatusCode = statusCode,
        };

        _client
            .PutObjectAsync(Arg.Any<PutObjectRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PutObjectResponse>(exception));

        var actual = await Assert.ThrowsAsync<AmazonS3Exception>(() =>
            _storage.StoreAsync(message, CancellationToken.None)
        );

        Assert.Same(exception, actual);
    }
}
