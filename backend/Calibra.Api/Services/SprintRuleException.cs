using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Calibra.Api.Services;

public sealed class SprintRuleException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class SprintRuleFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not SprintRuleException error) return;

        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = error.StatusCode,
            Title = error.Message,
        })
        { StatusCode = error.StatusCode };
        context.ExceptionHandled = true;
    }
}
