using Lkd.ValidacaoErros.Api.Domain;
using Lkd.ValidacaoErros.Api.Dtos;

namespace Lkd.ValidacaoErros.Api.Services;

/// <summary>
/// Regras do catálogo. Os erros saem como exceção de domínio: <see cref="ProductNotFoundException"/> (404) e
/// <see cref="DuplicateSkuException"/> (409). Quem fala HTTP é o <c>GlobalExceptionHandler</c>.
/// </summary>
public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(int limit, CancellationToken cancellationToken = default);

    Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
