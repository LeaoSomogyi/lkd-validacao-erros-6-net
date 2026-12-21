using Lkd.ValidacaoErros.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Controllers;

/// <summary>Peça 6: uma exceção que ninguém trata, de propósito.</summary>
[ApiController]
[Route("api/errors")]
public sealed class ErrorsController : ControllerBase
{
    public const string BoomMessage = "boom: falha proposital para mostrar o 500";

    /// <summary>A mensagem e a stack trace vão para o log; o cliente recebe só o 500 genérico.</summary>
    [HttpGet("boom")]
    [ProducesProblem(StatusCodes.Status500InternalServerError)]
    public IActionResult Boom() => throw new InvalidOperationException(BoomMessage);
}
