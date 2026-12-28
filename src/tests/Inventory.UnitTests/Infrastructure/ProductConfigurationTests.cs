using Inventory.Domain.Entity;
using Inventory.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Inventory.UnitTests.Infrastructure;

public class ProductConfigurationTests
{
    private static IEntityType GetProductEntityType()
    {
        // Building the model does not open a connection.
        var options = new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=unused;Database=unused;Trusted_Connection=True;")
            .Options;

        using var context = new InventoryDbContext(options);
        return context.GetService<IDesignTimeModel>()
            .Model.FindEntityType(typeof(Product))!;
    }

    [Fact]
    public void RowVersion_IsConfiguredAsSqlServerRowVersionConcurrencyToken()
    {
        var property = GetProductEntityType().FindProperty(nameof(Product.RowVersion))!;

        Assert.NotNull(property);
        Assert.True(property.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
        Assert.Equal("rowversion", property.GetColumnType());
    }

    [Fact]
    public void Sku_HasUniqueIndexWithExpectedName()
    {
        var entityType = GetProductEntityType();
        var sku = entityType.FindProperty(nameof(Product.Sku))!;

        var index = Assert.Single(entityType.GetIndexes(), i => i.Properties.SequenceEqual(new[] { sku }));

        Assert.True(index.IsUnique);
        Assert.Equal("IX_Products_Sku_Unique", index.GetDatabaseName());
    }

    [Fact]
    public void Sku_IsRequiredWithMaxLength50()
    {
        var sku = GetProductEntityType().FindProperty(nameof(Product.Sku))!;

        Assert.False(sku.IsNullable);
        Assert.Equal(50, sku.GetMaxLength());
    }
}
