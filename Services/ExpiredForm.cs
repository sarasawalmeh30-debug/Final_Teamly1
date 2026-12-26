using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TEAMLY.Web.Services;

/// <summary>A form left open while the account changed carries an old token. The page opens again instead of an empty error.</summary>
public sealed class ExpiredForm : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not IAntiforgeryValidationFailedResult) return;
        var request = context.HttpContext.Request;
        if (request.Headers.Accept.ToString().Contains("application/json"))
            context.Result = new BadRequestObjectResult(new { error = "The anti-forgery token is missing or invalid. Reload the page and retry." });
        else if (request.Headers.Accept.ToString().Contains("text/html"))
            context.Result = new LocalRedirectResult(Uri.TryCreate(request.Headers.Referer, UriKind.Absolute, out var from) && from.Authority == request.Host.Value
                ? from.PathAndQuery : "/");
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
