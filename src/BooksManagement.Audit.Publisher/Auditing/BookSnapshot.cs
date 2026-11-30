namespace BooksManagement.Audit.Publisher.Auditing;

public sealed record BookSnapshot(string Isbn, string Title, string Description);
