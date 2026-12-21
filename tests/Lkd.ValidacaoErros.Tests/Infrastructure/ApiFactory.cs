using Lkd.ValidacaoErros.Api.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;

namespace Lkd.ValidacaoErros.Tests.Infrastructure;

/// <summary>
/// Sobe a API inteira em memória (TestServer) a partir do <c>Program</c> real, com <c>ValidateScopes</c>,
/// <c>ValidateOnBuild</c> e <c>ValidateOnStart</c> ligados, trocando só o que encosta no Mongo. Motor: DataAnnotations
/// (o padrão). Ver <see cref="FluentApiFactory"/>.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key";

    /// <summary>Hora fixa dos testes (já truncada em milissegundos).</summary>
    public static readonly DateTimeOffset FixedNow = new(2026, 12, 21, 12, 0, 0, 123, TimeSpan.Zero);

    /// <summary>O valor de <c>App:Validation:Engine</c> desta factory.</summary>
    protected virtual string Engine => "DataAnnotations";

    /// <summary>Um cliente com a chave certa.</summary>
    public HttpClient CreateClientWithKey()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // Chegam ao Program como argumentos de linha de comando: vencem o appsettings.json.
        builder.UseSetting("App:ApiKey", ApiKey);
        builder.UseSetting("App:Validation:Engine", Engine);

        builder.ConfigureTestServices(services =>
        {
            // 1) Sem Mongo: nem o client, nem o database, nem o repository, nem a criação do índice no startup.
            //    Se sobrasse alguém dependendo deles, o ValidateOnBuild derrubaria a factory.
            services.RemoveAll<IMongoClient>();
            services.RemoveAll<IMongoDatabase>();
            services.RemoveAll<IProductRepository>();
            foreach (var descriptor in services
                .Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ProductIndexInitializer))
                .ToList())
            {
                services.Remove(descriptor);
            }

            // 2) O fake em memória (singleton: o "banco" vive enquanto a factory viver).
            services.AddSingleton<IProductRepository, InMemoryProductRepository>();

            // 3) Relógio fixo (último registro vence).
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedNow));
        });
    }
}

/// <summary>A mesma API com <c>App:Validation:Engine=FluentValidation</c>.</summary>
public sealed class FluentApiFactory : ApiFactory
{
    protected override string Engine => "FluentValidation";
}
