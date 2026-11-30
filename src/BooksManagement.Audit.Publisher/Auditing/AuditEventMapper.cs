using System.Security.Cryptography;
using System.Text;
using Amazon.Lambda.DynamoDBEvents;

namespace BooksManagement.Audit.Publisher.Auditing;

public static class AuditEventMapper
{
    public static BookAuditEvent Map(DynamoDBEvent.DynamodbStreamRecord record)
    {
        var stream = record.Dynamodb;
        var isbn = ReadAttribute(stream.Keys, "ISBN");
        var eventId = CreateEventId(record.EventID);

        var occurredAt = new DateTimeOffset(
            DateTime.SpecifyKind(stream.ApproximateCreationDateTime, DateTimeKind.Utc)
        );

        return record.EventName switch
        {
            "INSERT" => new BookAuditEvent(
                eventId,
                "BookCreated",
                occurredAt,
                isbn,
                Before: null,
                After: MapSnapshot(stream.NewImage)
            ),
            "MODIFY" => new BookAuditEvent(
                eventId,
                "BookUpdated",
                occurredAt,
                isbn,
                Before: MapSnapshot(stream.OldImage),
                After: MapSnapshot(stream.NewImage)
            ),
            "REMOVE" => new BookAuditEvent(
                eventId,
                "BookDeleted",
                occurredAt,
                isbn,
                Before: MapSnapshot(stream.OldImage),
                After: null
            ),
            _ => throw new InvalidOperationException("Unsupported stream event type."),
        };
    }

    private static BookSnapshot MapSnapshot(Dictionary<string, DynamoDBEvent.AttributeValue>? image)
    {
        return new BookSnapshot(
            ReadAttribute(image, "ISBN"),
            ReadAttribute(image, "Title"),
            ReadAttribute(image, "Description")
        );
    }

    private static string ReadAttribute(
        Dictionary<string, DynamoDBEvent.AttributeValue>? attributes,
        string name
    )
    {
        if (attributes is null)
        {
            throw new InvalidOperationException("Missing DynamoDB record attributes.");
        }

        if (!attributes.TryGetValue(name, out var attribute))
        {
            throw new InvalidOperationException($"Missing DynamoDB attribute: {name}.");
        }

        return attribute.S
            ?? throw new InvalidOperationException($"Attribute {name} must be a string.");
    }

    private static Guid CreateEventId(string streamEventId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(streamEventId);

        var bytes = Encoding.UTF8.GetBytes(streamEventId);
        var hash = SHA256.HashData(bytes);

        // Set UUID version 8 and RFC 9562 variant bits.
        hash[6] = (byte)((hash[6] & 0x0F) | 0x80);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);

        return new Guid(hash.AsSpan(0, 16), bigEndian: true);
    }
}
