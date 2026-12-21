using Lkd.ValidacaoErros.Api.Domain;

namespace Lkd.ValidacaoErros.Api.Repositories;

/// <summary>
/// Abstração de persistência, com as mesmas operações do <c>ProductRepository</c> do repo Java. Implementada pelo
/// <see cref="MongoProductRepository"/> (nos testes, por um fake em memória).
/// </summary>
public interface IProductRepository
{
    /// <summary>Até <paramref name="limit"/> produtos, em ordem de <c>_id</c>.</summary>
    Task<IReadOnlyList<Product>> GetAllAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>Retorna <c>null</c> se não existir OU se o id não for um ObjectId válido.</summary>
    Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <exception cref="DuplicateSkuException">Já existe um produto com este SKU.</exception>
    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>Substitui o documento inteiro. <c>false</c> se não encontrou.</summary>
    /// <exception cref="DuplicateSkuException">O SKU pertence a OUTRO produto.</exception>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary><c>false</c> se não encontrou.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
