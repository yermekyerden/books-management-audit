using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using BooksManagement.Audit.Auditing;
using NSubstitute;

namespace BooksManagement.Audit.UnitTests;

public sealed class FunctionTests
{
    private readonly IAuditStorage _storage = Substitute.For<IAuditStorage>();
    private readonly ILambdaContext _context = Substitute.For<ILambdaContext>();
    private readonly Function _function;

    public FunctionTests()
    {
        _context.Logger.Returns(Substitute.For<ILambdaLogger>());

        _function = new Function(_storage);
    }

    [Theory]
    [InlineData(AuditStorageResult.Stored)]
    [InlineData(AuditStorageResult.AlreadyStored)]
    public async Task HandleAsync_WhenStorageSucceeds_ReturnsNoFailures(
        AuditStorageResult storageResult
    )
    {
        var eventId = Guid.CreateVersion7();
        var body = $$"""{"eventId":"{{eventId}}"}""";
        var message = new AuditMessage(eventId, body);

        var sqsEvent = new SQSEvent { Records = [new() { MessageId = "message-1", Body = body }] };

        _storage.StoreAsync(message, Arg.Any<CancellationToken>()).Returns(storageResult);

        var response = await _function.HandleAsync(sqsEvent, _context);

        Assert.Empty(response.BatchItemFailures);

        await _storage.Received(1).StoreAsync(message, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenBatchContainsFailures_ContinuesProcessing()
    {
        var firstEventId = Guid.CreateVersion7();
        var failedEventId = Guid.CreateVersion7();
        var lastEventId = Guid.CreateVersion7();

        var firstBody = $$"""{"eventId":"{{firstEventId}}"}""";
        var failedBody = $$"""{"eventId":"{{failedEventId}}"}""";
        var lastBody = $$"""{"eventId":"{{lastEventId}}"}""";

        var firstMessage = new AuditMessage(firstEventId, firstBody);
        var failedMessage = new AuditMessage(failedEventId, failedBody);
        var lastMessage = new AuditMessage(lastEventId, lastBody);

        var sqsEvent = new SQSEvent
        {
            Records =
            [
                new() { MessageId = "message-1", Body = firstBody },
                new() { MessageId = "message-2", Body = "invalid-json" },
                new() { MessageId = "message-3", Body = failedBody },
                new() { MessageId = "message-4", Body = lastBody },
            ],
        };

        _storage
            .StoreAsync(firstMessage, Arg.Any<CancellationToken>())
            .Returns(AuditStorageResult.Stored);

        _storage
            .StoreAsync(failedMessage, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<AuditStorageResult>(
                    new InvalidOperationException("Storage unavailable.")
                )
            );

        _storage
            .StoreAsync(lastMessage, Arg.Any<CancellationToken>())
            .Returns(AuditStorageResult.Stored);

        var response = await _function.HandleAsync(sqsEvent, _context);

        var failedMessageIds = response.BatchItemFailures.Select(failure => failure.ItemIdentifier);

        Assert.Equal(["message-2", "message-3"], failedMessageIds);

        await _storage.Received(1).StoreAsync(firstMessage, Arg.Any<CancellationToken>());

        await _storage.Received(1).StoreAsync(failedMessage, Arg.Any<CancellationToken>());

        await _storage.Received(1).StoreAsync(lastMessage, Arg.Any<CancellationToken>());

        await _storage
            .Received(3)
            .StoreAsync(Arg.Any<AuditMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenBatchIsEmpty_ReturnsNoFailures()
    {
        var sqsEvent = new SQSEvent { Records = [] };

        var response = await _function.HandleAsync(sqsEvent, _context);

        Assert.Empty(response.BatchItemFailures);
        Assert.Empty(_storage.ReceivedCalls());
    }
}
