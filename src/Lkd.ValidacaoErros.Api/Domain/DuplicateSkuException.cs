namespace Lkd.ValidacaoErros.Api.Domain;

/// <summary>
/// Peça 4: já existe outro produto com este SKU. Quem descobre é o índice único <c>sku_unique</c> do Mongo; o
/// repository traduz o erro do driver para cá e o <c>GlobalExceptionHandler</c> devolve 409 com a extensão <c>sku</c>.
/// </summary>
public sealed class DuplicateSkuException(string sku, Exception? innerException = null)
    : Exception($"A product with SKU '{sku}' already exists.", innerException)
{
    public string Sku { get; } = sku;
}
