using System.ComponentModel.DataAnnotations;
using Lkd.ValidacaoErros.Api.Dtos;
using Lkd.ValidacaoErros.Api.Services;
using Lkd.ValidacaoErros.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Controllers;

/// <summary>
/// CRUD do catálogo. Repare no que NÃO está aqui: nenhum <c>try/catch</c>, nenhum <c>if (!ModelState.IsValid)</c>,
/// nenhum <c>return NotFound()</c>. Cada erro nasce no lugar certo e vira ProblemDetails no caminho de volta.
/// </summary>
[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductService productService) : ControllerBase
{
    private const int DefaultLimit = 20;

    /// <summary>
    /// Peça 1, em parâmetro: o <c>[Range]</c> vale direto no <c>limit</c>, e fora da faixa é 400 com <c>errors.limit</c>.
    /// Quem valida é o DataAnnotations nos DOIS motores: o FluentValidation não valida parâmetro primitivo.
    /// </summary>
    /// <remarks>
    /// Anulável por causa do <c>?limit=</c> vazio: com <c>int</c> seria 400 aqui e 200 no Spring, que trata o vazio como
    /// ausente. Com <c>int?</c>, vazio e ausente caem nos 20.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProductResponse>>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(
        [FromQuery, Range(1, 100, ErrorMessage = "limit must be between 1 and 100")] int? limit = DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        var products = await productService.GetAllAsync(limit ?? DefaultLimit, cancellationToken);
        return Ok(products);
    }

    [HttpGet("{id}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> GetById(string id, CancellationToken cancellationToken)
    {
        var product = await productService.GetByIdAsync(id, cancellationToken);
        return Ok(product);
    }

    [HttpPost]
    [RequireApiKey]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status401Unauthorized)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [RequireApiKey]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesValidationProblem]
    [ProducesProblem(StatusCodes.Status401Unauthorized)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<ProductResponse>> Update(
        string id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await productService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id}")]
    [RequireApiKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status401Unauthorized)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
