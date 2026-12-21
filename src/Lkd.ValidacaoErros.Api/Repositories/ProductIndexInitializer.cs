using Lkd.ValidacaoErros.Api.Domain;
using MongoDB.Driver;

namespace Lkd.ValidacaoErros.Api.Repositories;

/// <summary>
/// Peça 5: cria o índice único <c>sku_unique</c> no startup. É ele, e não um <c>if</c> no service, que garante um SKU por
/// produto. Java: um <c>ApplicationRunner</c> com <c>indexOps(...).createIndex(...)</c>.
/// </summary>
/// <remarks>
/// <para>
/// Um <see cref="IHostedService"/> termina o <c>StartAsync</c> ANTES de o servidor web aceitar conexões: não há janela em
/// que o POST funcione sem o índice.
/// </para>
/// <para>
/// Criar um índice que já existe com a MESMA definição não faz nada. Nome ou opções diferentes dariam
/// <c>IndexOptionsConflict</c>, e os dois repos podem apontar para o mesmo banco: a definição é idêntica à do Java.
/// </para>
/// </remarks>
public sealed class ProductIndexInitializer(IMongoDatabase database, ILogger<ProductIndexInitializer> logger) : IHostedService
{
    public const string IndexName = "sku_unique";

    public static CreateIndexModel<Product> SkuIndex { get; } = new(
        Builders<Product>.IndexKeys.Ascending(product => product.Sku),
        new CreateIndexOptions { Name = IndexName, Unique = true });

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var collection = database.GetCollection<Product>(MongoProductRepository.CollectionName);

        try
        {
            await collection.Indexes.CreateOneAsync(SkuIndex, cancellationToken: cancellationToken);
            logger.LogInformation("Índice único {IndexName} pronto em {Collection}",
                IndexName, MongoProductRepository.CollectionName);
        }
        catch (MongoCommandException ex) when (MongoErrors.IsDuplicateKey(ex))
        {
            // Volume antigo com SKUs repetidos (os posts #1 a #5 não tinham o índice). Avisa e sobe: o resto da API
            // funciona. Qualquer outro erro não é capturado e derruba o startup.
            logger.LogWarning(
                "Índice {IndexName} NÃO criado: a coleção {Collection} já tem SKUs repetidos, então o 409 de SKU "
                + "duplicado não vai funcionar. Para começar com o banco limpo: docker compose down -v. Erro: {Error}",
                IndexName, MongoProductRepository.CollectionName, ex.Message);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
