namespace BooksManagement.Audit.Publisher.Auditing;

public sealed record BookAuditEvent(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    string Isbn,
    BookSnapshot? Before,
    BookSnapshot? After
)
{
    public int SchemaVersion { get; } = 1;
}
