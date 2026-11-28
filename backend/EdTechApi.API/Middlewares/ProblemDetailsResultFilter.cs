using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace EdTechApi.API.Middlewares
{
    // Controllers answer rule violations with BadRequest("message") / NotFound("message"); this filter sends those as
    // ProblemDetails with the message in "detail", the same shape ExceptionMiddleware and [ApiController] produce.
    public class ProblemDetailsResultFilter(ProblemDetailsFactory factory) : IAlwaysRunResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext context)
        {
            if (context.Result is ObjectResult { StatusCode: >= 400, Value: string message } result)
            {
                var problem = factory.CreateProblemDetails(context.HttpContext, result.StatusCode, detail: message);
                context.Result = new ObjectResult(problem)
                {
                    StatusCode = problem.Status,
                    ContentTypes = { "application/problem+json" }
                };
            }
        }

        public void OnResultExecuted(ResultExecutedContext context) { }
    }
}
