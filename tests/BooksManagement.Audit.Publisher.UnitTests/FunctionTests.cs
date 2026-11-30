using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.DynamoDBEvents;
using Amazon.SQS;
using Amazon.SQS.Model;
using NSubstitute;

namespace BooksManagement.Audit.Publisher.UnitTests;

public sealed class FunctionTests
{
    private const string QueueUrl = "https://example.com/audit";

    private readonly IAmazonSQS _client = Substitute.For<IAmazonSQS>();
    private readonly ILambdaContext _context = Substitute.For<ILambdaContext>();
    private readonly Function _function;

    public FunctionTests()
    {
        _context.Logger.Returns(Substitute.For<ILambdaLogger>());

        _function = new Function(_client, QueueUrl);
    }

    [Fact]
    public async Task HandleAsync_ValidRecord_PublishesExpectedAuditMessage()
    {
        var streamEvent = new DynamoDBEvent { Records = [StreamRecords.Insert()] };

        SendMessageRequest? publishedRequest = null;

        _client
            .SendMessageAsync(
                Arg.Do<SendMessageRequest>(request => publishedRequest = request),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(new SendMessageResponse { MessageId = "message-1" }));

        var result = await _function.HandleAsync(streamEvent, _context);

        Assert.Empty(result.BatchItemFailures);
        Assert.NotNull(publishedRequest);
        Assert.Equal(QueueUrl, publishedRequest.QueueUrl);

        using var document = JsonDocument.Parse(publishedRequest.MessageBody);
        var root = document.RootElement;

        Assert.Equal(
            Guid.Parse("5fcd3129-b265-8849-a79e-b229c6c9967a"),
            root.GetProperty("eventId").GetGuid()
        );
        Assert.Equal("BookCreated", root.GetProperty("eventType").GetString());
        Assert.Equal(StreamRecords.Isbn, root.GetProperty("isbn").GetString());
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("before").ValueKind);
        Assert.Equal(
            new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero),
            root.GetProperty("occurredAt").GetDateTimeOffset()
        );

        var after = root.GetProperty("after");

        Assert.Equal(StreamRecords.Isbn, after.GetProperty("isbn").GetString());
        Assert.Equal("Clean Code", after.GetProperty("title").GetString());
        Assert.Equal("Updated description", after.GetProperty("description").GetString());
    }

    [Fact]
    public async Task HandleAsync_AllRecordsValid_PublishesEntireBatch()
    {
        var streamEvent = new DynamoDBEvent
        {
            Records =
            [
                StreamRecords.Insert("event-1", "100"),
                StreamRecords.Modify("event-2", "101"),
                StreamRecords.Remove("event-3", "102"),
            ],
        };

        _client
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new SendMessageResponse { MessageId = "message" }));

        var result = await _function.HandleAsync(streamEvent, _context);

        Assert.Empty(result.BatchItemFailures);

        await _client
            .Received(3)
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_PublicationFails_StopsAtFailedRecord()
    {
        var streamEvent = new DynamoDBEvent
        {
            Records =
            [
                StreamRecords.Insert("event-1", "100"),
                StreamRecords.Modify("event-2", "101"),
                StreamRecords.Remove("event-3", "102"),
            ],
        };

        _client
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new SendMessageResponse { MessageId = "message-1" }),
                Task.FromException<SendMessageResponse>(new AmazonSQSException("SQS unavailable"))
            );

        var result = await _function.HandleAsync(streamEvent, _context);

        var failure = Assert.Single(result.BatchItemFailures);

        Assert.Equal("101", failure.ItemIdentifier);

        await _client
            .Received(2)
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_InvalidRecord_ReturnsFailedSequenceNumber()
    {
        var invalidRecord = StreamRecords.Insert("event-1", "100");
        invalidRecord.EventName = "UNKNOWN";

        var streamEvent = new DynamoDBEvent
        {
            Records = [invalidRecord, StreamRecords.Insert("event-2", "101")],
        };

        var result = await _function.HandleAsync(streamEvent, _context);

        var failure = Assert.Single(result.BatchItemFailures);

        Assert.Equal("100", failure.ItemIdentifier);

        await _client
            .DidNotReceive()
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_EmptyBatch_DoesNotPublishMessages()
    {
        var streamEvent = new DynamoDBEvent { Records = [] };

        var result = await _function.HandleAsync(streamEvent, _context);

        Assert.Empty(result.BatchItemFailures);

        await _client
            .DidNotReceive()
            .SendMessageAsync(Arg.Any<SendMessageRequest>(), Arg.Any<CancellationToken>());
    }
}
