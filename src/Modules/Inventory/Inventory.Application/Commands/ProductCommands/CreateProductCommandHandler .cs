
namespace Inventory.Application.Commands.ProductCommands;

public class CreateProductCommandHandler(IProductRepository repository, IInventoryUnitOfWork unitOfWork) 
    : ICommandHandler<CreateProductCommand, Guid>
{

    private readonly IProductRepository _repository = repository;
    private readonly IInventoryUnitOfWork _unitOfWork = unitOfWork;

    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {

        var product = Product.Create(request.Name, request.Sku, request.Description, request.Price);

        _repository.Add(product);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success(product.Id);
        }


        catch (DbUpdateException ex) when (ex.InnerException != null)
        {
            return Result.Failure<Guid>(Error.Duplicate($"Product with SKU '{request.Sku}' already exists."));
        }


    }

}


