using FluentValidation;
using SharedKernel.Exceptions;

namespace BuildingBlocks.Application.Middlewares;

/// <summary>
/// Translates unhandled exceptions into HTTP responses:
/// <list type="bullet">
/// <item><see cref="ValidationException"/> → 400 with per-property <c>errors</c></item>
/// <item><see cref="NotFoundException"/> → 404</item>
/// <item><see cref="DomainException"/> (and subclasses) → 400</item>
/// <item>anything else → 500 with a generic message (details are logged, not returned)</item>
/// </list>
/// The body always carries an <c>error</c> string, which the SPA's error extractor reads.
/// </summary>
public class GlobalExceptionHandlerMiddleware
{
    internal const string UnexpectedErrorMessage = "An unexpected error occurred.";

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    public GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger)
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
        catch (Exception ex)
        {
            var (statusCode, body) = Map(ex);

            if (statusCode >= StatusCodes.Status500InternalServerError)
                _logger.LogError(ex, "An unhandled exception occurred while processing the request.");
            else
                _logger.LogWarning("Request failed with {StatusCode}: {Message}", statusCode, ex.Message);

            if (context.Response.HasStarted)
            {
                // Headers already sent; nothing safe to write. Let the server abort the response.
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(body));
        }
    }

    internal static (int StatusCode, object Body) Map(Exception exception) => exception switch
    {
        ValidationException validation => (
            StatusCodes.Status400BadRequest,
            new
            {
                error = "One or more validation errors occurred.",
                errors = validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray())
            }),

        NotFoundException notFound => (StatusCodes.Status404NotFound, new { error = notFound.Message }),

        DomainException domain => (StatusCodes.Status400BadRequest, new { error = domain.Message }),

        _ => (StatusCodes.Status500InternalServerError, new { error = UnexpectedErrorMessage })
    };
}
