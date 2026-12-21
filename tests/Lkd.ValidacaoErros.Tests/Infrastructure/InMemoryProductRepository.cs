using Lkd.ValidacaoErros.Api.Domain;
using Lkd.ValidacaoErros.Api.Repositories;
using MongoDB.Bson;

namespace Lkd.ValidacaoErros.Tests.Infrastructure;

/// <summary>
/// Fake em memória do repository: os testes exercitam o pipeline HTTP completo sem precisar de um MongoDB. Imita o
/// comportamento do repo real: id que não é ObjectId => "não encontrado"; lista em ordem de id; e o índice único, com
/// <see cref="DuplicateSkuException"/> quando o SKU é de OUTRO produto.
/// </summary>
public sealed class InMemoryProductRepository : IProductRepository
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Product> _store = new();

    public Task<IReadOnlyList<Product>> GetAllAsync(int limit, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // O hex do ObjectId, em ordem ordinal, ordena como o próprio ObjectId.
            return Task.FromResult<IReadOnlyList<Product>>(
                _store.Values.OrderBy(p => p.Id, StringComparer.Ordinal).Take(limit).Select(Clone).ToList());
        }
    }

    public Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_store.TryGetValue(id, out var product) ? Clone(product) : null);
        }
    }

    public Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            product.Id ??= ObjectId.GenerateNewId().ToString();
            EnsureUniqueSku(product);
            _store[product.Id] = Clone(product);
            return Task.FromResult(product);
        }
    }

    public Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (product.Id is null || !_store.ContainsKey(product.Id))
            {
                return Task.FromResult(false);
            }

            EnsureUniqueSku(product);
            _store[product.Id] = Clone(product);
            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_store.Remove(id));
        }
    }

    /// <summary>O papel do <c>sku_unique</c>.</summary>
    private void EnsureUniqueSku(Product product)
    {
        if (_store.Values.Any(other => other.Sku == product.Sku && other.Id != product.Id))
        {
            throw new DuplicateSkuException(product.Sku);
        }
    }

    private static Product Clone(Product p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Sku = p.Sku,
        Price = p.Price,
        Stock = p.Stock,
        CreatedAt = p.CreatedAt,
    };
}
