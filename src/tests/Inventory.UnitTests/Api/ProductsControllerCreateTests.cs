using Inventory.Api.Controllers;
using Inventory.Application.Commands.ProductCommands;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using SharedKernel.Domain;

namespace Inventory.UnitTests.Api;

public class ProductsControllerCreateTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly ProductsController _controller;

    private static readonly CreateProductCommand Command =
        new("Keyboard", "KB-001", "Mechanical keyboard", 49.99m);

    public ProductsControllerCreateTests()
    {
        _controller = new ProductsController(_mediator);
    }

    [Fact]
    public async Task Create_WhenSuccessful_ReturnsCreatedAtGetProductById()
    {
        var id = Guid.NewGuid();
        _mediator.Send(Command, Arg.Any<CancellationToken>()).Returns(Result.Success(id));

        var response = await _controller.Create(Command, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(response);
        Assert.Equal(nameof(ProductsController.GetProductById), created.ActionName);
        Assert.Equal(id, created.RouteValues!["id"]);
        var body = created.Value!;
        Assert.Equal(id, body.GetType().GetProperty("id")!.GetValue(body));
    }

    [Fact]
    public async Task Create_WhenDuplicateSku_ReturnsBadRequestWithError()
    {
        var error = Error.Duplicate("Product with SKU 'KB-001' already exists.");
        _mediator.Send(Command, Arg.Any<CancellationToken>()).Returns(Result.Failure<Guid>(error));

        var response = await _controller.Create(Command, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(response);
        Assert.Equal(error, badRequest.Value);
    }

    [Fact]
    public async Task Create_ForwardsCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        _mediator.Send(Command, Arg.Any<CancellationToken>()).Returns(Result.Success(Guid.NewGuid()));

        await _controller.Create(Command, cts.Token);

        await _mediator.Received(1).Send(Command, cts.Token);
    }
}
