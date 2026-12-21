namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// O gancho ÚNICO por onde passa todo ProblemDetails da aplicação: o 400, o 401 e o 415 do MVC
/// (<c>ProblemDetailsFactory</c>), o 404 de rota e o 405 (<c>UseStatusCodePages</c>) e o 404/409/500 das exceções
/// (<see cref="GlobalExceptionHandler"/>, via <c>IProblemDetailsService</c>).
/// Java: o <c>createResponseEntity</c> sobrescrito no <c>ApiExceptionHandler</c>.
/// </summary>
public static class ProblemDetailsCustomization
{
    public static void Apply(ProblemDetailsContext context)
    {
        var httpContext = context.HttpContext;
        var problem = context.ProblemDetails;

        // O caminho, sem a query string. É uma referência de URI (RFC 9457), então vai codificado, como no Spring.
        problem.Instance = httpContext.Request.Path.ToUriComponent();

        problem.Extensions["correlationId"] = CorrelationIdMiddleware.Get(httpContext);
    }
}
