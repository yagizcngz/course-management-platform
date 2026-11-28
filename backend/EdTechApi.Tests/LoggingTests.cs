using EdTechApi.API.Middlewares;
using EdTechApi.Business.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EdTechApi.Tests
{
    // Collects log entries so tests can assert what was logged.
    internal sealed class ListLogger<T> : ILogger<T>
    {
        public readonly List<(LogLevel Level, string Message, Exception? Error)> Entries = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception), exception));
    }

    // Server errors and simulated e-mails go to ILogger, not to the console.
    public class LoggingTests
    {
        private sealed class DevEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = Environments.Development;
            public string ApplicationName { get; set; } = "test";
            public string ContentRootPath { get; set; } = "";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }

        [Fact]
        public async Task An_unhandled_error_is_logged_and_hidden_from_the_client()
        {
            var logger = new ListLogger<ExceptionMiddleware>();
            var boom = new InvalidOperationException("secret detail");
            var middleware = new ExceptionMiddleware(_ => throw boom, logger);
            var context = new DefaultHttpContext { RequestServices = ErrorContractTests.Services };
            context.Response.Body = new MemoryStream();

            await middleware.InvokeAsync(context, ErrorContractTests.Services.GetRequiredService<IProblemDetailsService>());

            Assert.Equal(500, context.Response.StatusCode);
            var entry = Assert.Single(logger.Entries);
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Same(boom, entry.Error);
            context.Response.Body.Position = 0;
            Assert.DoesNotContain("secret detail", new StreamReader(context.Response.Body).ReadToEnd());
        }

        [Fact]
        public async Task A_simulated_email_is_logged_in_development()
        {
            var logger = new ListLogger<EmailService>();
            var service = new EmailService(new ConfigurationBuilder().Build(), new DevEnvironment(), logger);

            await service.SendEmailAsync("a@test", "Subject", "Body");

            Assert.Contains(logger.Entries, e => e.Level == LogLevel.Information && e.Message.Contains("a@test"));
        }
    }
}
