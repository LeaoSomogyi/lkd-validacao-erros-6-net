using Lkd.ValidacaoErros.Api.Configuration;
using Lkd.ValidacaoErros.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>Configuração inválida = o app não sobe.</summary>
public sealed class StartupTests
{
    [Theory]
    [InlineData("App:ApiKey", "   ")]
    [InlineData("App:Validation:Engine", "Xpto")]
    [InlineData("App:Validation:Engine", "7")]
    public void App_does_not_start_with_invalid_configuration(string key, string value)
    {
        using var factory = new ApiFactory();
        using var broken = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        // Só o fato de não subir: dependendo do instante, o WebApplicationFactory entrega a exceção original ou um
        // ObjectDisposedException do host que já caiu. A mensagem é conferida no teste de baixo.
        Assert.ThrowsAny<Exception>(() => broken.CreateClient());
    }

    [Theory]
    [InlineData("   ", "DataAnnotations", "App:ApiKey é obrigatória")]
    [InlineData("", "DataAnnotations", "App:ApiKey é obrigatória")]
    [InlineData("chave", "Xpto", "App:Validation:Engine")]
    [InlineData("chave", "7", "App:Validation:Engine inválido")]
    public void Startup_validation_explains_what_is_wrong(string apiKey, string engine, string expected)
    {
        using var services = BuildServices(apiKey, engine);

        // É o que o host chama antes de iniciar os hosted services e o servidor web.
        var validator = services.GetRequiredService<IStartupValidator>();
        var exception = Assert.ThrowsAny<Exception>(() => validator.Validate());

        Assert.Contains(expected, exception.ToString());
    }

    [Theory]
    [InlineData("DataAnnotations", ValidationEngine.DataAnnotations)]
    [InlineData("FluentValidation", ValidationEngine.FluentValidation)]
    public void Valid_configuration_passes(string engine, ValidationEngine expected)
    {
        using var services = BuildServices("chave", engine);

        services.GetRequiredService<IStartupValidator>().Validate();

        Assert.Equal(expected, services.GetRequiredService<IOptions<AppOptions>>().Value.Validation.Engine);
    }

    [Fact]
    public void DataAnnotations_is_the_default_engine() =>
        Assert.Equal(ValidationEngine.DataAnnotations, new AppOptions().Validation.Engine);

    private static ServiceProvider BuildServices(string apiKey, string engine)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:ApiKey"] = apiKey,
                ["App:Validation:Engine"] = engine,
            })
            .Build();

        return new ServiceCollection().AddAppOptions(configuration).BuildServiceProvider();
    }
}
