using System.Text.Json;
using BooksManagement.Audit.Auditing;

namespace BooksManagement.Audit.UnitTests.Auditing;

public sealed class AuditMessageTests
{
    [Fact]
    public void Parse_WhenMessageIsValid_PreservesOriginalBody()
    {
        var eventId = Guid.CreateVersion7();

        var body = $$"""
            {
                "eventId": "{{eventId}}",
                "eventType": "BookCreated",
                "schemaVersion": 1
            }
            """;

        var message = AuditMessage.Parse(body);

        Assert.Equal(eventId, message.EventId);
        Assert.Equal(body, message.Body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"eventId": null}""")]
    [InlineData("""{"eventId": 123}""")]
    [InlineData("""{"eventId": "invalid"}""")]
    [InlineData("""{"eventId": "00000000-0000-0000-0000-000000000000"}""")]
    public void Parse_WhenMessageIsInvalid_ThrowsJsonException(string body)
    {
        Assert.ThrowsAny<JsonException>(() => AuditMessage.Parse(body));
    }
}
