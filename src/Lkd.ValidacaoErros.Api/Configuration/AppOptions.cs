using System.ComponentModel.DataAnnotations;

namespace Lkd.ValidacaoErros.Api.Configuration;

/// <summary>
/// Seção <c>App</c> do appsettings. Sobrescrevível por variável de ambiente: <c>App__ApiKey</c>,
/// <c>App__Validation__Engine</c>. Validada no STARTUP (<see cref="AppOptionsExtensions.AddAppOptions"/>).
/// </summary>
/// <remarks>Java: <c>@ConfigurationProperties("app") @Validated record AppProperties(@NotBlank String apiKey)</c>.</remarks>
public sealed class AppOptions
{
    public const string SectionName = "App";

    [Required(ErrorMessage = "App:ApiKey é obrigatória (env App__ApiKey).")]
    public string ApiKey { get; set; } = string.Empty;

    public ValidationOptions Validation { get; set; } = new();
}

/// <summary>Seção <c>App:Validation</c>.</summary>
public sealed class ValidationOptions
{
    public ValidationEngine Engine { get; set; } = ValidationEngine.DataAnnotations;
}

/// <summary>Peça 2: quem valida o corpo das requisições. O contrato HTTP é o mesmo nos dois.</summary>
public enum ValidationEngine
{
    /// <summary>Padrão: os atributos do <c>ProductRequest</c>, ligados pelo próprio MVC.</summary>
    DataAnnotations,

    /// <summary>As regras do <c>ProductRequestValidator</c>, ligadas pelo <c>FluentValidationActionFilter</c>.</summary>
    FluentValidation,
}

public static class AppOptionsExtensions
{
    /// <summary>
    /// Bind + validação. Sem o <c>ValidateOnStart</c>, a configuração errada só apareceria na primeira requisição que
    /// lesse as options; com ele, o app NÃO SOBE.
    /// </summary>
    public static IServiceCollection AddAppOptions(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AppOptions>()
            // "App:Validation:Engine=Xpto" já falha AQUI, no bind: o texto não converte para o enum.
            .Bind(configuration.GetSection(AppOptions.SectionName))
            .ValidateDataAnnotations()
            // "App:Validation:Engine=7" converte (todo int cabe num enum), então a faixa é conferida à parte.
            .Validate(
                options => Enum.IsDefined(options.Validation.Engine),
                "App:Validation:Engine inválido. Use DataAnnotations (padrão) ou FluentValidation.")
            .ValidateOnStart();

        return services;
    }

    /// <summary>O nome do motor no contrato HTTP (<c>GET /api/validation</c>) e nos arquivos do k6.</summary>
    public static string ToContractName(this ValidationEngine engine) => engine switch
    {
        ValidationEngine.DataAnnotations => "data-annotations",
        ValidationEngine.FluentValidation => "fluent-validation",
        _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null),
    };
}
