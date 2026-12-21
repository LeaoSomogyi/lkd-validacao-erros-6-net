using Lkd.ValidacaoErros.Api.Configuration;
using Lkd.ValidacaoErros.Api.Dtos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Lkd.ValidacaoErros.Api.Controllers;

/// <summary>Diz qual motor de validação está ligado (<c>App:Validation:Engine</c>). O smoke e o k6 leem daqui.</summary>
[ApiController]
[Route("api/validation")]
public sealed class ValidationController(IOptions<AppOptions> options) : ControllerBase
{
    [HttpGet]
    public ActionResult<ValidationEngineResponse> Get() =>
        Ok(new ValidationEngineResponse(options.Value.Validation.Engine.ToContractName()));
}
