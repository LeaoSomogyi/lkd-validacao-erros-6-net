using FluentValidation;
using Lkd.ValidacaoErros.Api.Dtos;

namespace Lkd.ValidacaoErros.Api.Validation;

/// <summary>
/// Peça 2: as MESMAS regras do <see cref="ProductRequest"/>, agora em código (FluentValidation). A classe é testável
/// sem HTTP, aceita regra condicional e pode receber serviços no construtor.
/// </summary>
/// <remarks>
/// Todas as regras de uma cadeia rodam (<c>CascadeMode.Continue</c> é o padrão), e fora o <c>NotNull</c>/<c>NotEmpty</c>
/// elas ignoram <c>null</c>. É o mesmo comportamento dos atributos e do Bean Validation.
/// </remarks>
public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("name is required")
            .MaximumLength(100).WithMessage("name must have at most 100 characters");

        // PEGADINHA 1: o When() vale, por padrão, para TODA a cadeia até ali (ApplyConditionTo.AllValidators). Sem o
        // CurrentValidator, sku "" passaria sem erro nenhum: o When desligaria também o NotEmpty.
        // PEGADINHA 2: \z e não $. O Matches usa Regex.IsMatch, e no .NET o $ aceita um "\n" no fim ("KB-001\n").
        // O [RegularExpression] não tem esse problema: ele confere se o trecho casado cobre o texto inteiro.
        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("sku is required")
            .Matches(@"^[A-Z0-9-]{3,20}\z").WithMessage("sku must be 3 to 20 characters: A-Z, 0-9 or '-'")
                .When(x => !string.IsNullOrEmpty(x.Sku), ApplyConditionTo.CurrentValidator);

        // PrecisionScale(8, 2) = até 8 - 2 = 6 dígitos inteiros E até 2 decimais, conferidos em separado: é o
        // @Digits(integer = 6, fraction = 2). 1234567.8 tem 8 dígitos ao todo e mesmo assim é recusado.
        RuleFor(x => x.Price)
            .NotNull().WithMessage("price is required")
            .GreaterThan(0m).WithMessage("price must be greater than 0")
            .PrecisionScale(8, 2, ignoreTrailingZeros: true)
                .WithMessage("price must have at most 6 integer digits and 2 decimals");

        RuleFor(x => x.Stock)
            .NotNull().WithMessage("stock is required")
            .InclusiveBetween(0, 100000).WithMessage("stock must be between 0 and 100000");

        // E o SKU repetido? Dá para escrever MustAsync(async (sku, ct) => !await repository.ExistsAsync(sku, ct)), mas é uma
        // corrida: duas requisições passam na checagem e as duas gravam. Quem garante é o índice único (peça 5).
    }
}
