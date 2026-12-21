using Lkd.ValidacaoErros.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// Peça 4: exceção de domínio -> ProblemDetails (RFC 9457), À MÃO. No Spring a exceção já carrega o próprio erro
/// (<c>extends ErrorResponseException</c>) e não precisa de handler nenhum.
/// </summary>
/// <remarks>
/// O mais perto de "pronto" no ASP.NET Core é o <c>StatusCodeSelector</c> (.NET 9+):
/// <code>
/// app.UseExceptionHandler(new ExceptionHandlerOptions
/// {
///     StatusCodeSelector = ex => ex is ProductNotFoundException ? 404 : 500,
/// });
/// </code>
/// Ele escolhe só o STATUS. O title específico, o detail e a extensão <c>sku</c> continuariam por nossa conta.
/// </remarks>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = ToProblemDetails(exception);

        // Quando um IExceptionHandler devolve true, o middleware não registra a exceção (.NET 10): o log é nosso.
        // O correlation id entra pelo logging scope do CorrelationIdMiddleware, que está por fora de tudo.
        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Exceção não tratada em {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path.Value);
        }
        else
        {
            logger.LogWarning("{ExceptionType}: {Message}", exception.GetType().Name, exception.Message);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
            // PEGADINHA: sem os metadados do endpoint original, quem escreve é o DefaultProblemDetailsWriter, que se
            // recusa quando o Accept não admite JSON. O TryWriteAsync devolve false, o middleware assume e responde um
            // ProblemDetails genérico: somem o title, o detail e o sku. Com eles, quem escreve é o writer do MVC, que
            // responde problem+json de qualquer jeito (como o Spring).
            AdditionalMetadata = httpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint?.Metadata,
        });
    }

    /// <summary>
    /// Uma linha por exceção que o cliente deve entender; o resto é 500 genérico. O <c>type</c> (rfc9110) é preenchido
    /// pelo framework a partir do status.
    /// </summary>
    public static ProblemDetails ToProblemDetails(Exception exception) => exception switch
    {
        ProductNotFoundException notFound => new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Product not found",
            Detail = notFound.Message,
        },
        DuplicateSkuException duplicate => new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "SKU already exists",
            Detail = duplicate.Message,
            Extensions = { ["sku"] = duplicate.Sku },
        },
        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal Server Error",
            // Nunca vazar a mensagem interna nem a stack trace: elas vão para o log.
            Detail = "An unexpected error occurred.",
        },
    };
}
