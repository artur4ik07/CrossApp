using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Infrastructure;

public sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            DomainException or InvalidOperationException => new ProblemDetails
            {
                Title = "Порушення бізнес-правил домену",
                Status = StatusCodes.Status409Conflict,
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            },
            BadHttpRequestException => new ProblemDetails
            {
                Title = "Некоректний формат HTTP-запиту або JSON",
                Status = StatusCodes.Status400BadRequest,
                Detail = exception.Message,
                Instance = httpContext.Request.Path
            },
            _ => null
        };

        if (problem is null)
            return false;

        httpContext.Response.StatusCode = problem.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
