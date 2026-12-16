namespace DwccWorkOrderSystem.Services
{
    public interface IAuditService
    {
        // Adds a log entry. It is written by the next SaveChanges, together with the change itself.
        void Add(string action, string details, int? userId, string userName);
        Task WriteAsync(string action, string details, int? userId, string userName);
    }
}
