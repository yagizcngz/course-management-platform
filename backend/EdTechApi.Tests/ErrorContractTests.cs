using System.Text.Json;
using EdTechApi.API.Middlewares;
using EdTechApi.Core.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EdTechApi.Tests
{
    // Every error leaves the API as ProblemDetails with the user-facing message in "detail".
    public class ErrorContractTests
    {
        internal static readonly IServiceProvider Services =
            new ServiceCollection().AddLogging().AddProblemDetails().AddControllers().Services.BuildServiceProvider();

        internal static async Task<(int Status, string ContentType, JsonElement Body)> Throw(Exception ex)
        {
            var middleware = new ExceptionMiddleware(_ => throw ex, NullLogger<ExceptionMiddleware>.Instance);
            var context = new DefaultHttpContext { RequestServices = Services };
            context.Response.Body = new MemoryStream();
            await middleware.InvokeAsync(context, Services.GetRequiredService<IProblemDetailsService>());
            context.Response.Body.Position = 0;
            return (context.Response.StatusCode, context.Response.ContentType ?? "", JsonDocument.Parse(context.Response.Body).RootElement);
        }

        [Theory]
        [InlineData(typeof(NotFoundException), 404)]
        [InlineData(typeof(ForbiddenException), 403)]
        [InlineData(typeof(ConflictException), 409)]
        [InlineData(typeof(DomainException), 400)]
        public async Task A_domain_exception_keeps_its_message_and_gets_its_status(Type type, int status)
        {
            var (code, contentType, body) = await Throw((Exception)Activator.CreateInstance(type, "Kurs bulunamadı.")!);

            Assert.Equal(status, code);
            Assert.StartsWith("application/problem+json", contentType);
            Assert.Equal(status, body.GetProperty("status").GetInt32());
            Assert.Equal("Kurs bulunamadı.", body.GetProperty("detail").GetString());
        }

        [Fact]
        public async Task A_framework_argument_error_is_not_shown()
        {
            var (code, _, body) = await Throw(new ArgumentNullException("key"));

            Assert.Equal(400, code);
            Assert.Equal("Geçersiz istek.", body.GetProperty("detail").GetString());
        }

        [Fact]
        public void A_controller_error_message_becomes_problem_details()
        {
            var http = new DefaultHttpContext { RequestServices = Services };
            var context = new ResultExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()),
                [], new NotFoundObjectResult("Duyuru bulunamadı."), controller: new object());

            new ProblemDetailsResultFilter(Services.GetRequiredService<ProblemDetailsFactory>()).OnResultExecuting(context);

            var result = Assert.IsType<ObjectResult>(context.Result);
            var problem = Assert.IsType<ProblemDetails>(result.Value);
            Assert.Equal((404, 404, "Duyuru bulunamadı."), (result.StatusCode, problem.Status, problem.Detail));
            Assert.Contains("application/problem+json", result.ContentTypes);
        }
    }
}
