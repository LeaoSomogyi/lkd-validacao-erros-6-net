using Lkd.ValidacaoErros.Api.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Controllers;

/// <summary>Health check simples via controller, para paridade com o repo Java. O <c>stack</c> nomeia o arquivo do k6.</summary>
[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    public const string Stack = "aspnetcore-10";

    [HttpGet]
    public ActionResult<HealthResponse> Get() => Ok(new HealthResponse("UP", Stack));
}
