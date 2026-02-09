namespace WebApp.Services
{
    public interface IEmailService
    {
        Task SendPasswordResetEmailAsync(string toEmail, string resetLink);
        Task Send2FACodeAsync(string toEmail, string code);
    }
}
