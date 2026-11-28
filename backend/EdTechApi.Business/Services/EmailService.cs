using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using EdTechApi.Business.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EdTechApi.Business.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly IHostEnvironment _env;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, IHostEnvironment env, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _env = env;
            _logger = logger;
        }

        public async Task SendEmailAsync(string toEmail, string subject, string body)
        {
            var host = _configuration["Smtp:Host"];
            var portString = _configuration["Smtp:Port"];
            var enableSslString = _configuration["Smtp:EnableSsl"];
            var email = _configuration["Smtp:Email"];
            var password = _configuration["Smtp:Password"];

            // If SMTP is not configured (empty or the sample values from appsettings.example.json), log the e-mail instead of sending it
            var notConfigured = string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)
                || password.StartsWith("YOUR_") || password == "BURAYA_UYGULAMA_SIFRESI_GELECEK" || email == "your-email@gmail.com";
            if (notConfigured)
            {
                // outside development, codes never go to the log and nothing claims the mail was sent: sending fails
                if (!_env.IsDevelopment())
                    throw new InvalidOperationException("Smtp yapılandırılmamış; e-posta gönderilemiyor.");
                _logger.LogInformation("Simulated e-mail to {To}. Subject: {Subject}. Body: {Body}", toEmail, subject, body);
                return; // Simulate success
            }

            int port = int.TryParse(portString, out var p) ? p : 587;
            bool enableSsl = bool.TryParse(enableSslString, out var e) ? e : true;

            using (var client = new SmtpClient(host, port))
            {
                client.Credentials = new NetworkCredential(email, password);
                client.EnableSsl = enableSsl;

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(email!, "EdTech E-Kurs Sistemi"), // notConfigured above returned on a blank address
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = true
                };

                mailMessage.To.Add(toEmail);

                await client.SendMailAsync(mailMessage);
            }
        }
    }
}
