using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// Só documentação (OpenAPI): esta operação pode responder <paramref name="statusCode"/> com um
/// <see cref="ProblemDetails"/> em <c>application/problem+json</c>. Java: <c>@ApiResponse</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class ProducesProblemAttribute(int statusCode)
    : ProducesResponseTypeAttribute(typeof(ProblemDetails), statusCode, "application/problem+json");

/// <summary>Só documentação (OpenAPI): o 400 com a lista de campos (<c>errors</c>).</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ProducesValidationProblemAttribute()
    : ProducesResponseTypeAttribute(
        typeof(ValidationProblemDetails),
        StatusCodes.Status400BadRequest,
        "application/problem+json");
