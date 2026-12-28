using Inventory.Application.Abstractions;
using Inventory.Application.Commands.ProductCommands;
using Inventory.Domain.Entity;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SharedKernel.Domain;

namespace Inventory.UnitTests.Application;

public class CreateProductCommandHandlerTests
{
    private readonly IProductRepository _repository = Substitute.For<IProductRepository>();
    private readonly IInventoryUnitOfWork _unitOfWork = Substitute.For<IInventoryUnitOfWork>();
    private readonly CreateProductCommandHandler _handler;

    private static readonly CreateProductCommand Command =
        new("Keyboard", "KB-001", "Mechanical keyboard", 49.99m);

    public CreateProductCommandHandlerTests()
    {
        _handler = new CreateProductCommandHandler(_repository, _unitOfWork);
    }

    [Fact]
    public async Task Handle_WhenSaveSucceeds_AddsProductAndReturnsItsId()
    {
        Product? added = null;
        _repository.When(r => r.Add(Arg.Any<Product>())).Do(c => added = c.Arg<Product>());

        var result = await _handler.Handle(Command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(added);
        Assert.Equal(added!.Id, result.Value);
        Assert.Equal(Command.Name, added.Name);
        Assert.Equal(Command.Sku, added.Sku);
        Assert.Equal(Command.Description, added.Description);
        Assert.Equal(Command.Price, added.Price);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DoesNotPreCheckSkuExistence()
    {
        await _handler.Handle(Command, CancellationToken.None);

        await _repository.DidNotReceiveWithAnyArgs().ExistsAsync(default!, default);
    }

    [Fact]
    public async Task Handle_PassesCancellationTokenToSave()
    {
        using var cts = new CancellationTokenSource();

        await _handler.Handle(Command, cts.Token);

        await _unitOfWork.Received(1).SaveChangesAsync(cts.Token);
    }

    [Fact]
    public async Task Handle_WhenUniqueConstraintViolated_ReturnsDuplicateFailure()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException("save failed", new Exception("Cannot insert duplicate key row")));

        var result = await _handler.Handle(Command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Error.DuplicateCode, result.Error.Code);
        Assert.Equal("Product with SKU 'KB-001' already exists.", result.Error.Description);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public async Task Handle_WhenDbUpdateExceptionHasNoInnerException_Rethrows()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateException("save failed"));

        await Assert.ThrowsAsync<DbUpdateException>(() => _handler.Handle(Command, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenNonDbException_Propagates()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => _handler.Handle(Command, CancellationToken.None));
    }
}
