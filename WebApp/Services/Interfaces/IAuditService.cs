namespace WebApp.Services
{
    public interface IAuditService
    {
        Task LogAsync(string action, string? userId, string? email, bool success, string? details = null);
    }
}
