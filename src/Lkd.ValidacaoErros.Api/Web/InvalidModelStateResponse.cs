using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// Peça 3: a <c>InvalidModelStateResponseFactory</c>. O 400 com a lista de campos já vem PRONTO no
/// <c>[ApiController]</c>; aqui só (1) separamos "o corpo nem é JSON" de "o corpo tem campos inválidos", (2) pomos o
/// <c>detail</c> da série e (3) ordenamos o <c>errors</c>.
/// </summary>
/// <remarks>
/// Java: o <c>ApiExceptionHandler</c> monta o <c>errors</c> à mão, em <c>handleMethodArgumentNotValid</c> (corpo) e
/// <c>handleHandlerMethodValidationException</c> (parâmetros), e o "Invalid JSON" em <c>handleHttpMessageNotReadable</c>.
/// </remarks>
public static class InvalidModelStateResponse
{
    public const string InvalidJsonTitle = "Invalid JSON";
    public const string InvalidJsonDetail = "The request body is not valid JSON for this endpoint.";
    public const string ValidationDetail = "See the 'errors' field for details.";

    public static IActionResult Create(ActionContext context)
    {
        // O ProblemDetailsFactory preenche type e title pelo status e aplica o CustomizeProblemDetails (instance, correlationId).
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

        var problem = HasUnreadableBody(context.ModelState)
            ? factory.CreateProblemDetails(
                context.HttpContext,
                StatusCodes.Status400BadRequest,
                title: InvalidJsonTitle,
                detail: InvalidJsonDetail)
            : CreateValidationProblem(factory, context);

        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    }

    private static ValidationProblemDetails CreateValidationProblem(ProblemDetailsFactory factory, ActionContext context)
    {
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext,
            context.ModelState,
            StatusCodes.Status400BadRequest,
            detail: ValidationDetail);

        // Ordem fixa, igual nos dois motores e no Java: chaves e mensagens em ordem alfabética (ordinal).
        problem.Errors = new SortedDictionary<string, string[]>(
            problem.Errors.ToDictionary(
                error => error.Key,
                error => error.Value.Order(StringComparer.Ordinal).ToArray()),
            StringComparer.Ordinal);

        return problem;
    }

    /// <summary>
    /// O corpo não virou um objeto. A pista está nas CHAVES do <see cref="ModelStateDictionary"/>: o System.Text.Json usa
    /// o caminho do erro (<c>$</c>, <c>$.price</c>) e o corpo vazio usa a chave vazia.
    /// </summary>
    /// <remarks>
    /// PEGADINHA: nesses casos o MVC acrescenta também <c>"request": ["The request field is required."]</c> (o parâmetro
    /// da action ficou nulo). Por isso basta UMA chave do corpo, e esta regra vem antes da validação.
    /// Cuidado ao reaproveitar: uma regra de CLASSE (<c>IValidatableObject</c> sem nome de membro, ou
    /// <c>RuleFor(x =&gt; x)</c>) também usa a chave vazia.
    /// </remarks>
    private static bool HasUnreadableBody(ModelStateDictionary modelState) =>
        modelState.Any(entry => entry.Value is { Errors.Count: > 0 } && IsBodyKey(entry.Key));

    private static bool IsBodyKey(string key) =>
        key is "" or "$"
        || key.StartsWith("$.", StringComparison.Ordinal)
        || key.StartsWith("$[", StringComparison.Ordinal);
}
