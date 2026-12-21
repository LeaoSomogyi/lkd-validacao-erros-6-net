using Lkd.ValidacaoErros.Api.Domain;
using Lkd.ValidacaoErros.Api.Web;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>Peça 4: a tabela "exceção -> ProblemDetails" que no Spring não precisa existir.</summary>
public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public void ProductNotFoundException_is_404()
    {
        var problem = GlobalExceptionHandler.ToProblemDetails(new ProductNotFoundException("42"));

        Assert.Equal(404, problem.Status);
        Assert.Equal("Product not found", problem.Title);
        Assert.Equal("Product '42' was not found.", problem.Detail);
        Assert.Empty(problem.Extensions);
    }

    [Fact]
    public void DuplicateSkuException_is_409_with_the_sku_extension()
    {
        var problem = GlobalExceptionHandler.ToProblemDetails(new DuplicateSkuException("KB-001"));

        Assert.Equal(409, problem.Status);
        Assert.Equal("SKU already exists", problem.Title);
        Assert.Equal("A product with SKU 'KB-001' already exists.", problem.Detail);
        Assert.Equal("KB-001", problem.Extensions["sku"]);
    }

    [Fact]
    public void Any_other_exception_is_a_generic_500()
    {
        var problem = GlobalExceptionHandler.ToProblemDetails(new InvalidOperationException("segredo interno"));

        Assert.Equal(500, problem.Status);
        Assert.Equal("Internal Server Error", problem.Title);
        Assert.Equal("An unexpected error occurred.", problem.Detail);
        Assert.Empty(problem.Extensions);
    }
}
