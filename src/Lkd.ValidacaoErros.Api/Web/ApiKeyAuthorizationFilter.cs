using System.Security.Cryptography;
using System.Text;
using Lkd.ValidacaoErros.Api.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Options;

namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// Peça 7: a API key como AUTHORIZATION filter. Nos posts #1 a #5 era um action filter, e um POST sem chave com corpo
/// inválido dava 400 no .NET e 401 no Java. Agora os dois dão 401.
/// </summary>
/// <remarks>
/// A ordem do MVC é authorization -> resource -> model binding -> action filters. O 400 e o 415 nascem em action filters
/// (<c>ModelStateInvalidFilter</c>, ordem -2000; <c>UnsupportedContentTypeFilter</c>, ordem -3000), então nada que
/// rode daqui em diante perde para eles: o corpo nem chega a ser lido.
/// Java: <c>HandlerInterceptor.preHandle</c>, que também roda antes da leitura do corpo.
/// </remarks>
public sealed class ApiKeyAuthorizationFilter(
    IOptions<AppOptions> options,
    ProblemDetailsFactory problemDetailsFactory,
    ILogger<ApiKeyAuthorizationFilter> logger) : IAsyncAuthorizationFilter
{
    public const string HeaderName = "X-Api-Key";

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var provided = httpContext.Request.Headers[HeaderName].FirstOrDefault();

        if (string.IsNullOrEmpty(provided))
        {
            context.Result = Unauthorized(httpContext, $"Missing {HeaderName} header.");
        }
        else if (!IsValid(provided, options.Value.ApiKey))
        {
            context.Result = Unauthorized(httpContext, $"Invalid {HeaderName} header.");
        }

        return Task.CompletedTask;
    }

    private ObjectResult Unauthorized(HttpContext httpContext, string detail)
    {
        logger.LogWarning("{Detail} {Method} {Path}", detail, httpContext.Request.Method, httpContext.Request.Path.Value);

        // Title "Unauthorized" e type rfc9110 saem do status; instance e correlationId, do CustomizeProblemDetails.
        var problem = problemDetailsFactory.CreateProblemDetails(
            httpContext,
            StatusCodes.Status401Unauthorized,
            detail: detail);

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>Comparação em tempo constante (evita timing attack na comparação da chave).</summary>
    private static bool IsValid(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}
