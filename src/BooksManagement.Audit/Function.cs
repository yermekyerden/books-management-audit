using Amazon.Lambda.Core;
using Amazon.Lambda.Serialization.SystemTextJson;
using Amazon.Lambda.SQSEvents;
using Amazon.S3;
using BooksManagement.Audit.Auditing;
using BooksManagement.Audit.Infrastructure.S3;

namespace BooksManagement.Audit;

public sealed class Function(IAuditStorage storage)
{
    private const string AuditBucketNameVariable = "AUDIT_BUCKET_NAME";

    public Function()
        : this(CreateStorage()) { }

    [LambdaSerializer(typeof(DefaultLambdaJsonSerializer))]
    public async Task<SQSBatchResponse> HandleAsync(SQSEvent sqsEvent, ILambdaContext context)
    {
        var failures = new List<SQSBatchResponse.BatchItemFailure>();

        foreach (var record in sqsEvent.Records)
        {
            try
            {
                var message = AuditMessage.Parse(record.Body);

                var result = await storage.StoreAsync(message, CancellationToken.None);

                context.Logger.LogInformation(
                    "Processed audit event {EventId} with storage result {StorageResult}",
                    message.EventId,
                    result
                );
            }
            catch (Exception exception)
            {
                context.Logger.LogError(
                    "Failed to process SQS message {MessageId}: {ErrorType}",
                    record.MessageId,
                    exception.GetType().Name
                );

                failures.Add(
                    new SQSBatchResponse.BatchItemFailure { ItemIdentifier = record.MessageId }
                );
            }
        }

        return new SQSBatchResponse(failures);
    }

    private static S3AuditStorage CreateStorage()
    {
        var bucketName = Environment.GetEnvironmentVariable(AuditBucketNameVariable);

        if (string.IsNullOrWhiteSpace(bucketName))
        {
            throw new InvalidOperationException($"{AuditBucketNameVariable} must be configured.");
        }

        return new S3AuditStorage(new AmazonS3Client(), bucketName);
    }
}
