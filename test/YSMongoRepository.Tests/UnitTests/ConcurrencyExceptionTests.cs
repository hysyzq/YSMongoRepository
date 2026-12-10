using Xunit;

namespace MongoRepository.Tests.UnitTests;

[Trait("Category", "Exceptions")]
public class ConcurrencyExceptionTests
{
    [Fact]
    public void DefaultConstructor_Should_Create_Exception()
    {
        var ex = new ConcurrencyException();

        Assert.IsType<ConcurrencyException>(ex);
        Assert.Null(
            ex.Message
            == "Exception of type 'MongoRepository.ConcurrencyException' was thrown."
                ? null
                : ex.InnerException
        );
    }

    [Fact]
    public void MessageConstructor_Should_Set_Message()
    {
        var ex = new ConcurrencyException("conflict detected");

        Assert.Equal("conflict detected", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public void MessageAndInnerExceptionConstructor_Should_Set_Both()
    {
        var inner = new InvalidOperationException("inner");
        var ex = new ConcurrencyException("outer message", inner);

        Assert.Equal("outer message", ex.Message);
        Assert.Same(inner, ex.InnerException);
    }
}
