using Lkd.ValidacaoErros.Api.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Lkd.ValidacaoErros.Api.Repositories;

/// <summary>
/// Implementação com o driver oficial <c>MongoDB.Driver</c>. Scoped; o <see cref="IMongoClient"/>/
/// <see cref="IMongoDatabase"/> são singleton (pool de conexões, thread-safe).
/// </summary>
/// <remarks>
/// Peça 5: o ÚNICO lugar do repo com <c>try/catch</c> de negócio. Ele traduz infraestrutura ("chave duplicada") em
/// domínio (<see cref="DuplicateSkuException"/>). No Java metade disso vem pronta: o Spring Data já converte o
/// <c>MongoWriteException</c> em <c>DuplicateKeyException</c>; aqui a categoria do erro é conferida à mão.
/// </remarks>
public sealed class MongoProductRepository(IMongoDatabase database) : IProductRepository
{
    public const string CollectionName = "products";

    private readonly IMongoCollection<Product> _collection = database.GetCollection<Product>(CollectionName);

    public async Task<IReadOnlyList<Product>> GetAllAsync(int limit, CancellationToken cancellationToken = default)
    {
        var products = await _collection
            .Find(Builders<Product>.Filter.Empty)
            .Sort(Builders<Product>.Sort.Ascending(p => p.Id))
            .Limit(limit)
            .ToListAsync(cancellationToken);

        return products;
    }

    public async Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        // Id que não é ObjectId => tratamos como "não encontrado" (404), igual ao repo Java.
        if (!ObjectId.TryParse(id, out _))
        {
            return null;
        }

        return await _collection
            .Find(Builders<Product>.Filter.Eq(p => p.Id, id))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        // Gera o ObjectId no cliente (explícito, sem depender de convenção do driver).
        product.Id ??= ObjectId.GenerateNewId().ToString();

        try
        {
            await _collection.InsertOneAsync(product, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (MongoErrors.IsDuplicateKey(ex))
        {
            throw new DuplicateSkuException(product.Sku, ex);
        }

        return product;
    }

    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id is null || !ObjectId.TryParse(product.Id, out _))
        {
            return false;
        }

        try
        {
            // Manter o próprio SKU não é conflito: o índice compara com os OUTROS documentos.
            var result = await _collection.ReplaceOneAsync(
                Builders<Product>.Filter.Eq(p => p.Id, product.Id),
                product,
                cancellationToken: cancellationToken);

            return result.MatchedCount > 0;
        }
        catch (MongoWriteException ex) when (MongoErrors.IsDuplicateKey(ex))
        {
            throw new DuplicateSkuException(product.Sku, ex);
        }
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _collection.DeleteOneAsync(
            Builders<Product>.Filter.Eq(p => p.Id, id),
            cancellationToken);

        return result.DeletedCount > 0;
    }
}
