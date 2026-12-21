using Lkd.ValidacaoErros.Api.Domain;

namespace Lkd.ValidacaoErros.Api.Dtos;

/// <summary>Mapeamento entidade ⇄ DTO, à mão de propósito: mapeadores são o tema do post #4.</summary>
public static class ProductMappings
{
    public static ProductResponse ToResponse(this Product product) => new(
        product.Id ?? string.Empty,
        product.Name,
        product.Sku,
        product.Price,
        product.Stock,
        product.CreatedAt);

    /// <summary>
    /// Copia os campos editáveis do request para a entidade (POST e PUT). Só é chamado depois da validação, então
    /// nada aqui é nulo de verdade: o <c>!</c> diz isso ao compilador.
    /// </summary>
    public static void ApplyTo(this ProductRequest request, Product product)
    {
        product.Name = request.Name!;
        product.Sku = request.Sku!;
        product.Price = request.Price!.Value;
        product.Stock = request.Stock!.Value;
    }
}
