using SharedKernel.Domain;

namespace Inventory.UnitTests.SharedKernel;

public class ResultTests
{
    [Fact]
    public void Success_WithValue_ReturnsSuccessfulResultCarryingValue()
    {
        var id = Guid.NewGuid();

        var result = Result.Success(id);

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
        Assert.Equal(id, result.Value);
    }

    [Fact]
    public void GenericFailure_ReturnsFailedResultCarryingError()
    {
        var error = Error.Duplicate("duplicate");

        Result<Guid> result = Result.Failure<Guid>(error);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void GenericFailure_AccessingValue_Throws()
    {
        var result = Result.Failure<Guid>(Error.Duplicate("duplicate"));

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void GenericFailure_WithErrorNone_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Result.Failure<Guid>(Error.None));
    }
}

public class ErrorTests
{
    [Fact]
    public void Duplicate_UsesDuplicateCodeAndDescription()
    {
        var error = Error.Duplicate("Product with SKU 'ABC' already exists.");

        Assert.Equal(Error.DuplicateCode, error.Code);
        Assert.Equal("Error.Duplicate", error.Code);
        Assert.Equal("Product with SKU 'ABC' already exists.", error.Description);
    }

    [Fact]
    public void Duplicate_IsDistinctFromConflict()
    {
        Assert.NotEqual(Error.Conflict("x").Code, Error.Duplicate("x").Code);
    }
}
