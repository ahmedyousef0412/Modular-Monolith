using System.Text.Json;
using BuildingBlocks.Application.Middlewares;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using SharedKernel.Exceptions;

namespace BuildingBlocks.UnitTests.Middlewares;

public class GlobalExceptionHandlerMiddlewareTests
{
    // Mirrors a module-specific subclass such as Identity's InvalidCredentialsException.
    private sealed class CustomDomainException(string message) : DomainException(message);

    private static async Task<(int Status, string ContentType, JsonElement Body)> InvokeWith(Exception? toThrow)
    {
        var middleware = new GlobalExceptionHandlerMiddleware(
            _ => toThrow is null ? Task.CompletedTask : throw toThrow,
            NullLogger<GlobalExceptionHandlerMiddleware>.Instance);

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        var body = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        return (context.Response.StatusCode, context.Response.ContentType ?? "", body);
    }

    [Fact]
    public async Task NoException_PassesThroughUntouched()
    {
        var (status, _, body) = await InvokeWith(null);

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal(JsonValueKind.Undefined, body.ValueKind);
    }

    [Fact]
    public async Task NotFoundException_Returns404WithMessage()
    {
        var (status, contentType, body) = await InvokeWith(new NotFoundException("Product", Guid.Empty));

        Assert.Equal(StatusCodes.Status404NotFound, status);
        Assert.Equal("application/json", contentType);
        Assert.Contains("was not found", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task DomainException_Returns400WithMessage()
    {
        var (status, _, body) = await InvokeWith(new DomainException("Price cannot be negative."));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Price cannot be negative.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task DomainExceptionSubclass_Returns400WithMessage()
    {
        var (status, _, body) = await InvokeWith(new CustomDomainException("Invalid email or password."));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal("Invalid email or password.", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task ValidationException_Returns400WithErrorsGroupedByProperty()
    {
        var exception = new ValidationException(new[]
        {
            new ValidationFailure("Quantity", "Quantity must be greater than 0."),
            new ValidationFailure("Quantity", "Quantity must be less than 1000."),
            new ValidationFailure("ProductId", "ProductId is required.")
        });

        var (status, _, body) = await InvokeWith(exception);

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("error").GetString()));

        var errors = body.GetProperty("errors");
        Assert.Equal(2, errors.GetProperty("Quantity").GetArrayLength());
        Assert.Equal("ProductId is required.", errors.GetProperty("ProductId")[0].GetString());
    }

    [Fact]
    public async Task UnexpectedException_Returns500WithoutLeakingDetails()
    {
        var (status, _, body) = await InvokeWith(
            new InvalidOperationException("Connection string 'Server=prod;Password=secret' failed"));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        var error = body.GetProperty("error").GetString();
        Assert.Equal("An unexpected error occurred.", error);
        Assert.DoesNotContain("secret", error);
    }
}
