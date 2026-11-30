using Amazon.Lambda.DynamoDBEvents;

namespace BooksManagement.Audit.Publisher.UnitTests;

internal static class StreamRecords
{
    public const string Isbn = "9780132350884";

    public static DynamoDBEvent.DynamodbStreamRecord Insert(
        string eventId = "stream-event-1",
        string sequenceNumber = "100"
    )
    {
        var record = Create("INSERT", eventId, sequenceNumber);

        record.Dynamodb.NewImage = CreateImage("Updated description");

        return record;
    }

    public static DynamoDBEvent.DynamodbStreamRecord Modify(
        string eventId = "stream-event-1",
        string sequenceNumber = "100"
    )
    {
        var record = Create("MODIFY", eventId, sequenceNumber);

        record.Dynamodb.OldImage = CreateImage("Original description");
        record.Dynamodb.NewImage = CreateImage("Updated description");

        return record;
    }

    public static DynamoDBEvent.DynamodbStreamRecord Remove(
        string eventId = "stream-event-1",
        string sequenceNumber = "100"
    )
    {
        var record = Create("REMOVE", eventId, sequenceNumber);

        record.Dynamodb.OldImage = CreateImage("Original description");

        return record;
    }

    private static DynamoDBEvent.DynamodbStreamRecord Create(
        string eventName,
        string eventId,
        string sequenceNumber
    )
    {
        return new()
        {
            EventID = eventId,
            EventName = eventName,
            EventSource = "aws:dynamodb",
            Dynamodb = new()
            {
                SequenceNumber = sequenceNumber,
                ApproximateCreationDateTime = new DateTime(
                    year: 2026,
                    month: 11,
                    day: 29,
                    hour: 12,
                    minute: 0,
                    second: 0,
                    DateTimeKind.Utc
                ),
                StreamViewType = "NEW_AND_OLD_IMAGES",
                Keys = new() { ["ISBN"] = new() { S = Isbn } },
            },
        };
    }

    private static Dictionary<string, DynamoDBEvent.AttributeValue> CreateImage(string description)
    {
        return new()
        {
            ["ISBN"] = new() { S = Isbn },
            ["Title"] = new() { S = "Clean Code" },
            ["Description"] = new() { S = description },
        };
    }
}
