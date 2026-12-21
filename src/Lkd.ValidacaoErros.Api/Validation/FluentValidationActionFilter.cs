using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Lkd.ValidacaoErros.Api.Validation;

/// <summary>
/// Peça 2: liga o FluentValidation ao MVC, À MÃO. É o que o pacote FluentValidation.AspNetCore (depreciado) fazia,
/// com duas diferenças: aqui a validação é assíncrona de verdade, e dá para ver onde ela acontece.
/// </summary>
/// <remarks>
/// Action filter com a ordem padrão (0), então roda DEPOIS do <c>ModelStateInvalidFilter</c> do <c>[ApiController]</c>
/// (ordem -2000): JSON quebrado e <c>limit</c> fora da faixa já viraram 400 antes de chegar aqui.
/// </remarks>
public sealed class FluentValidationActionFilter(IOptions<ApiBehaviorOptions> apiBehavior) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            // IValidator<ProductRequest> existe; IValidator<string> (o id) não, e o argumento passa direto.
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(argument),
                context.HttpContext.RequestAborted);

            foreach (var failure in result.Errors)
            {
                context.ModelState.AddModelError(ToJsonPath(failure.PropertyName), failure.ErrorMessage);
            }
        }

        if (!context.ModelState.IsValid)
        {
            // A MESMA fábrica do modo DataAnnotations: por isso a resposta é idêntica.
            context.Result = apiBehavior.Value.InvalidModelStateResponseFactory(context);
            return;
        }

        await next();
    }

    /// <summary>"Address.City" -> "address.city": o FluentValidation fala em propriedades do C#; o cliente, em JSON.</summary>
    private static string ToJsonPath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
