using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using BooksManagement.Audit.Auditing;

namespace BooksManagement.Audit.Infrastructure.S3;

public sealed class S3AuditStorage(IAmazonS3 client, string bucketName) : IAuditStorage
{
    public async Task<AuditStorageResult> StoreAsync(
        AuditMessage message,
        CancellationToken cancellationToken
    )
    {
        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = $"audit/{message.EventId:D}.json",
            ContentBody = message.Body,
            ContentType = "application/json",
            IfNoneMatch = "*",
        };

        try
        {
            await client.PutObjectAsync(request, cancellationToken);

            return AuditStorageResult.Stored;
        }
        catch (AmazonS3Exception exception)
            when (exception.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            return AuditStorageResult.AlreadyStored;
        }
    }
}
