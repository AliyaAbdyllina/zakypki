using Microsoft.AspNetCore.Mvc;

namespace backend;

public sealed class ApiExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiExceptionHandlerMiddleware> _logger;

    public ApiExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<ApiExceptionHandlerMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var operation = $"{context.Request.Method} {context.Request.Path.Value}";
            var errorType = exception.GetType().Name;
            int? requestId = null;
            var pathSegments = context.Request.Path.Value?
                .Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (pathSegments is { Length: >= 3 }
                && string.Equals(pathSegments[0], "api", StringComparison.OrdinalIgnoreCase)
                && string.Equals(pathSegments[1], "purchase-requests", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(pathSegments[2], out var parsedId))
            {
                requestId = parsedId;
            }

            context.Items.TryGetValue("materialId", out var materialId);
            if (requestId is not null && materialId is not null)
            {
                _logger.LogError(
                    "{Operation} failed; requestId={RequestId}; materialId={MaterialId}; error={ErrorType}",
                    operation,
                    requestId,
                    materialId,
                    errorType);
            }
            else if (requestId is not null)
            {
                _logger.LogError(
                    "{Operation} failed; requestId={RequestId}; error={ErrorType}",
                    operation,
                    requestId,
                    errorType);
            }
            else if (materialId is not null)
            {
                _logger.LogError(
                    "{Operation} failed; materialId={MaterialId}; error={ErrorType}",
                    operation,
                    materialId,
                    errorType);
            }
            else
            {
                _logger.LogError("{Operation} failed; error={ErrorType}", operation, errorType);
            }

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Не удалось обработать запрос",
                Type = "about:blank",
                Instance = context.Request.Path,
            };

            await context.Response.WriteAsJsonAsync(
                problem,
                contentType: "application/problem+json",
                options: null,
                cancellationToken: context.RequestAborted);
        }
    }
}
