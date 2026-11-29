using System.Text.Json;

namespace BooksManagement.Audit.Auditing;

public sealed record AuditMessage(Guid EventId, string Body)
{
    public static AuditMessage Parse(string body)
    {
        using var document = JsonDocument.Parse(body);

        var root = document.RootElement;

        if (root.ValueKind is not JsonValueKind.Object)
        {
            throw new JsonException("The audit message must be a JSON object.");
        }

        if (!root.TryGetProperty("eventId", out var property))
        {
            throw new JsonException("The audit message must contain an event ID.");
        }

        if (property.ValueKind is not JsonValueKind.String)
        {
            throw new JsonException("The event ID must be a string.");
        }

        if (!property.TryGetGuid(out var eventId))
        {
            throw new JsonException("The event ID must be a valid GUID.");
        }

        if (eventId == Guid.Empty)
        {
            throw new JsonException("The event ID must not be empty.");
        }

        return new AuditMessage(eventId, body);
    }
}
