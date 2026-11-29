namespace BooksManagement.Audit.Auditing;

/// <summary>
/// Provides persistent storage for audit messages.
/// </summary>
public interface IAuditStorage
{
    /// <summary>
    /// Stores an audit message without overwriting an existing event.
    /// </summary>
    /// <returns>
    /// Indicates whether the event was newly stored or already existed.
    /// </returns>
    Task<AuditStorageResult> StoreAsync(AuditMessage message, CancellationToken cancellationToken);
}
