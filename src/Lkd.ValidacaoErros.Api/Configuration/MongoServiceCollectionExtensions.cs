using Lkd.ValidacaoErros.Api.Repositories;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Lkd.ValidacaoErros.Api.Configuration;

public static class MongoServiceCollectionExtensions
{
    /// <summary>
    /// MongoDB: <see cref="IMongoClient"/> e <see cref="IMongoDatabase"/> como <b>singleton</b> (o client mantém o pool de
    /// conexões e é thread-safe), o repository como scoped e a criação do índice único no startup.
    /// </summary>
    public static IServiceCollection AddMongo(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MongoOptions>(configuration.GetSection(MongoOptions.SectionName));

        services.AddSingleton<IMongoClient>(_ =>
        {
            var connectionString = configuration.GetConnectionString(MongoOptions.ConnectionStringName);
            return new MongoClient(string.IsNullOrWhiteSpace(connectionString)
                ? MongoOptions.DefaultConnectionString
                : connectionString);
        });

        services.AddSingleton<IMongoDatabase>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            return sp.GetRequiredService<IMongoClient>().GetDatabase(options.Database);
        });

        services.AddScoped<IProductRepository, MongoProductRepository>();
        services.AddHostedService<ProductIndexInitializer>();

        return services;
    }
}
