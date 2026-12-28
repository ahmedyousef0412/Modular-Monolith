using Inventory.Domain.Entity;
using SharedKernel.Exceptions;

namespace Inventory.UnitTests.Domain;

public class ProductTests
{
    [Fact]
    public void Create_WithValidArguments_SetsProperties()
    {
        var product = Product.Create("Keyboard", "KB-001", "Mechanical keyboard", 49.99m);

        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal("Keyboard", product.Name);
        Assert.Equal("KB-001", product.Sku);
        Assert.Equal("Mechanical keyboard", product.Description);
        Assert.Equal(49.99m, product.Price);
    }

    [Fact]
    public void Create_GeneratesUniqueIds()
    {
        var a = Product.Create("A", "SKU-A", "desc", 1m);
        var b = Product.Create("B", "SKU-B", "desc", 1m);

        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void Create_AllowsZeroPrice()
    {
        var product = Product.Create("Free", "FREE-1", "desc", 0m);

        Assert.Equal(0m, product.Price);
    }

    [Theory]
    [InlineData(null, "SKU", "desc", "Name is required.")]
    [InlineData(" ", "SKU", "desc", "Name is required.")]
    [InlineData("Name", "", "desc", "SKU is required.")]
    [InlineData("Name", "SKU", "  ", "Description is required.")]
    public void Create_WithMissingRequiredField_ThrowsDomainException(
        string? name, string sku, string description, string expectedMessage)
    {
        var ex = Assert.Throws<DomainException>(() => Product.Create(name!, sku, description, 1m));

        Assert.Equal(expectedMessage, ex.Message);
    }

    [Fact]
    public void Create_WithNegativePrice_ThrowsDomainException()
    {
        var ex = Assert.Throws<DomainException>(() => Product.Create("Name", "SKU", "desc", -0.01m));

        Assert.Equal("Price cannot be negative.", ex.Message);
    }
}
