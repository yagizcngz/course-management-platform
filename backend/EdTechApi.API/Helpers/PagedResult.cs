using EdTechApi.Core.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.API.Helpers
{
    public static class PagedResult
    {
        public const string TotalCountHeader = "X-Total-Count"; // exposed to the browser in the CORS policy

        // 200 with the page's rows as a plain array and the total in X-Total-Count
        public static OkObjectResult OkPage<T>(this ControllerBase controller, Paged<T> page)
        {
            controller.HttpContext?.Response.Headers[TotalCountHeader] = page.Total.ToString();
            return controller.Ok(page.Items);
        }
    }
}
