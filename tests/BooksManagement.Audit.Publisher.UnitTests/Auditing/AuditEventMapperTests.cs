using BooksManagement.Audit.Publisher.Auditing;

namespace BooksManagement.Audit.Publisher.UnitTests.Auditing;

public sealed class AuditEventMapperTests
{
    [Fact]
    public void Map_InsertRecord_ReturnsBookCreated()
    {
        var record = StreamRecords.Insert();

        var result = AuditEventMapper.Map(record);

        Assert.Equal("BookCreated", result.EventType);
        Assert.Equal(StreamRecords.Isbn, result.Isbn);
        Assert.Null(result.Before);
        Assert.Equal(
            new BookSnapshot(StreamRecords.Isbn, "Clean Code", "Updated description"),
            result.After
        );
        Assert.Equal(1, result.SchemaVersion);
    }

    [Fact]
    public void Map_ModifyRecord_ReturnsBookUpdated()
    {
        var record = StreamRecords.Modify();

        var result = AuditEventMapper.Map(record);

        Assert.Equal("BookUpdated", result.EventType);
        Assert.Equal(
            new BookSnapshot(StreamRecords.Isbn, "Clean Code", "Original description"),
            result.Before
        );
        Assert.Equal(
            new BookSnapshot(StreamRecords.Isbn, "Clean Code", "Updated description"),
            result.After
        );
    }

    [Fact]
    public void Map_RemoveRecord_ReturnsBookDeleted()
    {
        var record = StreamRecords.Remove();

        var result = AuditEventMapper.Map(record);

        Assert.Equal("BookDeleted", result.EventType);
        Assert.Equal(
            new BookSnapshot(StreamRecords.Isbn, "Clean Code", "Original description"),
            result.Before
        );
        Assert.Null(result.After);
    }

    [Fact]
    public void Map_ValidRecord_PreservesStreamTimestamp()
    {
        var record = StreamRecords.Insert();

        var result = AuditEventMapper.Map(record);

        Assert.Equal(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero), result.OccurredAt);
    }

    [Fact]
    public void Map_SameStreamEventId_ReturnsSameAuditEventId()
    {
        var firstRecord = StreamRecords.Insert(eventId: "stream-event-1");
        var secondRecord = StreamRecords.Insert(eventId: "stream-event-1");

        var first = AuditEventMapper.Map(firstRecord);
        var second = AuditEventMapper.Map(secondRecord);

        Assert.Equal(first.EventId, second.EventId);
    }

    [Fact]
    public void Map_DifferentStreamEventIds_ReturnsDifferentAuditEventIds()
    {
        var firstRecord = StreamRecords.Insert(eventId: "stream-event-1");
        var secondRecord = StreamRecords.Insert(eventId: "stream-event-2");

        var first = AuditEventMapper.Map(firstRecord);
        var second = AuditEventMapper.Map(secondRecord);

        Assert.NotEqual(first.EventId, second.EventId);
    }

    [Fact]
    public void Map_KnownStreamEventId_ReturnsExpectedUuid()
    {
        var record = StreamRecords.Insert(eventId: "stream-event-1");

        var result = AuditEventMapper.Map(record);

        Assert.Equal(Guid.Parse("5fcd3129-b265-8849-a79e-b229c6c9967a"), result.EventId);
        Assert.Equal(8, result.EventId.Version);
    }

    [Fact]
    public void Map_UnsupportedEventType_Throws()
    {
        var record = StreamRecords.Insert();
        record.EventName = "UNKNOWN";

        Assert.Throws<InvalidOperationException>(() => AuditEventMapper.Map(record));
    }

    [Fact]
    public void Map_MissingRequiredImage_Throws()
    {
        var record = StreamRecords.Insert();
        record.Dynamodb.NewImage = null!;

        Assert.Throws<InvalidOperationException>(() => AuditEventMapper.Map(record));
    }

    [Theory]
    [InlineData("ISBN")]
    [InlineData("Title")]
    [InlineData("Description")]
    public void Map_MissingRequiredAttribute_Throws(string attribute)
    {
        var record = StreamRecords.Insert();
        record.Dynamodb.NewImage.Remove(attribute);

        Assert.Throws<InvalidOperationException>(() => AuditEventMapper.Map(record));
    }

    [Fact]
    public void Map_NonStringAttribute_Throws()
    {
        var record = StreamRecords.Insert();
        record.Dynamodb.NewImage["Title"] = new() { N = "123" };

        Assert.Throws<InvalidOperationException>(() => AuditEventMapper.Map(record));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Map_EmptyStreamEventId_Throws(string eventId)
    {
        var record = StreamRecords.Insert(eventId: eventId);

        Assert.Throws<ArgumentException>(() => AuditEventMapper.Map(record));
    }
}
