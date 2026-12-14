using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Messaging_App.Filters;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class RequireRequestedWithHeaderAttribute : ActionFilterAttribute
{
    public const string HeaderValue = "XMLHttpRequest";

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if(context.HttpContext.Request.Headers.XRequestedWith != HeaderValue)
        {
            context.Result = new BadRequestObjectResult($"The X-Requested-With: {HeaderValue} header is required");
        }
    }
}
