using System.Text.Json;
using Amazon.Lambda.Core;
using Amazon.Lambda.DynamoDBEvents;
using Amazon.Lambda.Serialization.SystemTextJson;
using Amazon.SQS;
using Amazon.SQS.Model;
using BooksManagement.Audit.Publisher.Auditing;

namespace BooksManagement.Audit.Publisher;

public sealed class Function(IAmazonSQS client, string queueUrl)
{
    private const string AuditQueueUrlVariable = "AUDIT_QUEUE_URL";

    public Function()
        : this(new AmazonSQSClient(), GetQueueUrl()) { }

    [LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]
    public async Task<StreamsEventResponse> HandleAsync(
        DynamoDBEvent streamEvent,
        ILambdaContext context
    )
    {
        foreach (var record in streamEvent.Records)
        {
            var sequenceNumber = record.Dynamodb.SequenceNumber;

            ArgumentException.ThrowIfNullOrWhiteSpace(sequenceNumber);

            try
            {
                var auditEvent = AuditEventMapper.Map(record);
                var body = JsonSerializer.Serialize(auditEvent, JsonSerializerOptions.Web);

                var request = new SendMessageRequest { QueueUrl = queueUrl, MessageBody = body };

                var response = await client.SendMessageAsync(request, CancellationToken.None);

                context.Logger.LogInformation(
                    "Published audit event {EventId} as SQS message {MessageId}",
                    auditEvent.EventId,
                    response.MessageId
                );
            }
            catch (Exception exception)
            {
                context.Logger.LogError(
                    "Failed to publish stream record {SequenceNumber}: {ErrorType}",
                    sequenceNumber,
                    exception.GetType().Name
                );

                return new StreamsEventResponse
                {
                    BatchItemFailures = [new() { ItemIdentifier = sequenceNumber }],
                };
            }
        }

        return new StreamsEventResponse { BatchItemFailures = [] };
    }

    private static string GetQueueUrl()
    {
        var queueUrl = Environment.GetEnvironmentVariable(AuditQueueUrlVariable);

        if (string.IsNullOrWhiteSpace(queueUrl))
        {
            throw new InvalidOperationException($"{AuditQueueUrlVariable} must be configured.");
        }

        return queueUrl;
    }
}
