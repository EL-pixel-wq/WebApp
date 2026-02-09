using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace WebApp.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task SendPasswordResetEmailAsync(string toEmail, string resetLink)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(
                _configuration["Email:SenderName"],
                _configuration["Email:SenderEmail"]));
            message.To.Add(new MailboxAddress("", toEmail));
            message.Subject = "Reset Your Password - Fresh Farm Market";

            message.Body = new TextPart("html")
            {
                Text = $@"
                    <!DOCTYPE html>
                    <html>
                    <head>
                        <style>
                            body {{ font-family: Arial, sans-serif; background: #f4f4f4; padding: 20px; }}
                            .container {{ background: white; padding: 30px; border-radius: 10px; max-width: 600px; margin: 0 auto; }}
                            .button {{ background: #667eea; color: white; padding: 15px 30px; text-decoration: none; border-radius: 5px; display: inline-block; margin: 20px 0; }}
                            .warning {{ color: #666; font-size: 14px; margin-top: 20px; }}
                        </style>
                    </head>
                    <body>
                        <div class='container'>
                            <h2>🔐 Password Reset Request</h2>
                            <p>Hello,</p>
                            <p>You requested to reset your password for Fresh Farm Market.</p>
                            <p>Click the button below to reset your password:</p>
                            <a href='{resetLink}' class='button'>Reset Password</a>
                            <p class='warning'>⏰ This link will expire in 1 hour. If you didn't request this, please ignore this email.</p>
                        </div>
                    </body>
                    </html>"
            };

            await SendEmailAsync(message);
        }

        public async Task Send2FACodeAsync(string toEmail, string code)
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(
                _configuration["Email:SenderName"],
                _configuration["Email:SenderEmail"]));
            message.To.Add(new MailboxAddress("", toEmail));
            message.Subject = "Your Login Verification Code - Fresh Farm Market";

            message.Body = new TextPart("html")
            {
                Text = $@"
                    <!DOCTYPE html>
                    <html>
                    <head>
                        <style>
                            body {{ font-family: Arial, sans-serif; background: #f4f4f4; padding: 20px; }}
                            .container {{ background: white; padding: 30px; border-radius: 10px; max-width: 600px; margin: 0 auto; }}
                            .code {{ font-size: 32px; font-weight: bold; color: #2563eb; letter-spacing: 8px; text-align: center; padding: 20px; background: #f0f4ff; border-radius: 8px; margin: 20px 0; }}
                            .warning {{ color: #666; font-size: 14px; margin-top: 20px; }}
                        </style>
                    </head>
                    <body>
                        <div class='container'>
                            <h2>Verification Code</h2>
                            <p>Your login verification code is:</p>
                            <div class='code'>{code}</div>
                            <p class='warning'>This code will expire in 5 minutes. If you didn't try to log in, please change your password immediately.</p>
                        </div>
                    </body>
                    </html>"
            };

            await SendEmailAsync(message);
        }

        private async Task SendEmailAsync(MimeMessage message)
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(
                _configuration["Email:SmtpHost"],
                int.Parse(_configuration["Email:SmtpPort"]!),
                SecureSocketOptions.StartTls);
            await client.AuthenticateAsync(
                _configuration["Email:SenderEmail"],
                _configuration["Email:SenderPassword"]);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}
