using FluentValidation;
using Lkd.ValidacaoErros.Api.Configuration;
using Lkd.ValidacaoErros.Api.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.Extensions.Options;

namespace Lkd.ValidacaoErros.Api.Validation;

public static class ValidationExtensions
{
    /// <summary>
    /// Tudo que este post mexe na validação do MVC: o nome das chaves, o formato do 400 e o motor
    /// (<c>App:Validation:Engine</c>).
    /// </summary>
    public static IServiceCollection AddLkdValidation(this IServiceCollection services)
    {
        // Chaves com o nome JSON ("name") e não o do C# ("Name").
        services.Configure<MvcOptions>(options =>
            options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider()));

        // Peça 3: o 400 do [ApiController] já vem pronto; a fábrica só ajusta detalhes.
        services.Configure<ApiBehaviorOptions>(options =>
            options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);

        // Peça 2: os validators são registrados sempre (Scoped, o padrão do pacote); quem decide se alguém os chama é o motor.
        services.AddValidatorsFromAssemblyContaining<ProductRequestValidator>();
        services.AddSingleton<IConfigureOptions<MvcOptions>, ValidationEngineSetup>();

        return services;
    }

    /// <summary>
    /// Desliga os atributos do DTO nos tipos que têm um <c>IValidator&lt;T&gt;</c>. Os atributos continuam na classe,
    /// porque o OpenAPI lê deles; sem isto, cada erro sairia duas vezes (a mensagem do atributo e a do FluentValidation).
    /// </summary>
    /// <remarks>
    /// O <see cref="SuppressChildValidationMetadataProvider"/> é do próprio MVC (que o usa para <c>Stream</c>,
    /// <c>Uri</c>...): marca <c>ValidateChildren = false</c> e a validação não desce para as propriedades daquele tipo.
    /// O <c>[Range]</c> do <c>limit</c> fica no parâmetro da action, não num tipo desses, e continua valendo.
    /// </remarks>
    public static void SkipDataAnnotationsForFluentTypes(this MvcOptions options)
    {
        foreach (var scan in AssemblyScanner.FindValidatorsInAssemblyContaining<ProductRequestValidator>())
        {
            var validatedType = scan.InterfaceType.GetGenericArguments()[0]; // IValidator<ProductRequest> -> ProductRequest
            options.ModelMetadataDetailsProviders.Add(new SuppressChildValidationMetadataProvider(validatedType));
        }
    }

    /// <summary>
    /// Configura o MVC lendo o motor das options JÁ validadas, e não da configuração crua no <c>Program.cs</c>.
    /// </summary>
    private sealed class ValidationEngineSetup(IOptions<AppOptions> appOptions) : IConfigureOptions<MvcOptions>
    {
        public void Configure(MvcOptions options)
        {
            if (appOptions.Value.Validation.Engine != ValidationEngine.FluentValidation)
            {
                return;
            }

            options.SkipDataAnnotationsForFluentTypes();
            options.Filters.Add<FluentValidationActionFilter>();
        }
    }
}
