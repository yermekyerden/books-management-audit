# Books Management Audit

Event-driven audit processing for Sunrise Sprint, implemented using .NET 10
and AWS Lambda.

## Architecture

```mermaid
flowchart LR
    DynamoDB --> Streams[DynamoDB Streams]
    Streams --> Publisher[Publisher Lambda]
    Publisher --> SQS
    SQS --> Storage[Storage Lambda]
    Storage --> S3
    SQS --> DLQ
    Publisher --> Failures[Failed records bucket]
```

## Components

| Project                         | Responsibility                                                            |
| ------------------------------- | ------------------------------------------------------------------------- |
| BooksManagement.Audit.Publisher | Convert DynamoDB stream records into audit events and publish them to SQS |
| BooksManagement.Audit           | Consume SQS messages and persist their original JSON in S3                |

## Audit contract

Each event includes `eventId`, `eventType`, `occurredAt`, `isbn`,
`before`, `after` and `schemaVersion`.

| Event       | Before        | After        |
| ----------- | ------------- | ------------ |
| BookCreated | null          | Created book |
| BookUpdated | Previous book | Updated book |
| BookDeleted | Deleted book  | null         |

Event IDs are deterministic UUIDv8 values derived from DynamoDB stream
event identifiers. Timestamps represent approximate stream creation time.

Read operations, rejected mutations and unchanged updates do not generate events.

## Reliability

DynamoDB Streams captures persisted changes without requiring the API
to perform a separate SQS write.

Both Lambdas support partial batch failure reporting. The publisher stops
at the first failed record. The storage function reports failures
individually.

S3 conditional writes prevent repeated storage of the same event ID.
SQS provides at-least-once delivery, not exactly-once processing.

Discarded stream records are preserved in a dedicated S3 bucket when
failure delivery succeeds. Failed SQS messages are routed to a dead-letter
queue after the configured retry limit.

## Development

Requirements: .NET 10 SDK, Just and local .NET tools.

    just restore
    just check
    just package audit
    just package publisher
    just package-all
    just audit

Tests cover event mapping, deterministic identifiers, serialization,
batch failure behavior and conditional S3 storage.

## Configuration

| Function  | Environment variable |
| --------- | -------------------- |
| Publisher | AUDIT_QUEUE_URL      |
| Storage   | AUDIT_BUCKET_NAME    |

Configuration is supplied by CloudFormation.

## CI/CD

GitHub Actions restores dependencies, verifies formatting, builds,
tests and packages both functions.

Deployment uses temporary OIDC credentials. Packages are uploaded to
content-addressed S3 keys. The pipeline updates unpublished function code,
verifies its checksum, publishes a numbered version and promotes the
live alias.

Event source mappings invoke the live aliases, not $LATEST.

Rollback is performed by promoting a previously verified compatible
version to the live alias.

Published versions include function configuration. Configuration updates
must therefore be published and promoted as well.

## Limitations

DynamoDB Streams retention and bounded retries limit automatic recovery.
Manual failure replay is not automated. SQS Standard does not guarantee
global ordering.

The standard solution restore uses dependency lock files. Lambda packaging
may perform additional runtime-specific dependency resolution.
