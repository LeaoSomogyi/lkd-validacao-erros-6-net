using Lkd.ValidacaoErros.Api.Domain;
using Lkd.ValidacaoErros.Api.Dtos;
using Lkd.ValidacaoErros.Api.Repositories;

namespace Lkd.ValidacaoErros.Api.Services;

/// <summary>Regras do catálogo. <b>Scoped</b> (convenção da série para services no .NET).</summary>
/// <remarks>
/// Peça 5: não existe um "o SKU já existe?" antes de gravar. A checagem prévia é uma corrida; quem decide é o índice
/// único, e o repository devolve <see cref="DuplicateSkuException"/>.
/// </remarks>
public sealed class ProductService(IProductRepository repository, TimeProvider timeProvider) : IProductService
{
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(int limit, CancellationToken cancellationToken = default)
    {
        var products = await repository.GetAllAsync(limit, cancellationToken);
        return products.Select(product => product.ToResponse()).ToList();
    }

    public async Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var product = await FindAsync(id, cancellationToken);
        return product.ToResponse();
    }

    public async Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = new Product { CreatedAt = UtcNowMillis() };
        request.ApplyTo(product);

        var created = await repository.AddAsync(product, cancellationToken);
        return created.ToResponse();
    }

    public async Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        // PUT = substituição dos campos editáveis; id e createdAt continuam os do documento atual.
        var product = await FindAsync(id, cancellationToken);
        request.ApplyTo(product);

        if (!await repository.UpdateAsync(product, cancellationToken))
        {
            throw new ProductNotFoundException(id); // removido entre a leitura e a gravação
        }

        return product.ToResponse();
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!await repository.DeleteAsync(id, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }
    }

    private async Task<Product> FindAsync(string id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new ProductNotFoundException(id);

    /// <summary>
    /// O BSON date do Mongo guarda MILISSEGUNDOS. Truncamos aqui para que a resposta do POST
    /// seja idêntica à de um GET posterior (sem os 7 dígitos de ticks do .NET).
    /// </summary>
    private DateTime UtcNowMillis()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
