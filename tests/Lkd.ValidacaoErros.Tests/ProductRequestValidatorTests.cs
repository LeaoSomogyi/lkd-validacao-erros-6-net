using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Lkd.ValidacaoErros.Api.Dtos;
using Lkd.ValidacaoErros.Api.Validation;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>
/// O que o FluentValidation permite e o atributo não: testar a regra sem HTTP, direto na classe. E a prova de que o
/// <c>PrecisionScale(8, 2)</c> e o <c>[DecimalDigits(6, 2)]</c> decidem igual (e igual ao <c>@Digits</c> do Java).
/// </summary>
public sealed class ProductRequestValidatorTests
{
    private const string DigitsMessage = "price must have at most 6 integer digits and 2 decimals";

    [Theory]
    [InlineData("0.01", true)]
    [InlineData("199.90", true)]
    [InlineData("199.900", true)]       // zeros à direita não contam
    [InlineData("100000", true)]
    [InlineData("999999.99", true)]
    [InlineData("999999.9900000", true)]
    [InlineData("0.001", false)]
    [InlineData("0.105", false)]        // Math.Round do banqueiro não pode "consertar" o valor
    [InlineData("999999.999", false)]
    [InlineData("1000000", false)]
    [InlineData("1234567.8", false)]    // 8 dígitos ao todo, mas 7 inteiros
    [InlineData("1234567.891", false)]
    public void Both_engines_agree_on_price_digits(string price, bool valid)
    {
        var value = decimal.Parse(price, CultureInfo.InvariantCulture);
        var request = new ProductRequest { Name = "Teclado", Sku = "KB-001", Price = value, Stock = 0 };

        var fluent = new ProductRequestValidator().Validate(request);

        Assert.Equal(valid, new DecimalDigitsAttribute(6, 2).IsValid(value));
        Assert.Equal(valid, fluent.IsValid);
        var expected = valid ? Array.Empty<string>() : new[] { DigitsMessage };
        Assert.Equal(expected, fluent.Errors.Select(error => error.ErrorMessage));
    }

    [Fact]
    public void DecimalDigits_ignores_null_and_sign()
    {
        ValidationAttribute digits = new DecimalDigitsAttribute(6, 2);

        Assert.True(digits.IsValid(null));
        Assert.True(digits.IsValid(-999999.99m));
        Assert.False(digits.IsValid(-1000000m));
    }

    /// <summary>
    /// O <c>When</c> do <c>Matches</c> usa <c>ApplyConditionTo.CurrentValidator</c>. Com o padrão (<c>AllValidators</c>),
    /// o SKU vazio passaria sem erro nenhum.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Empty_sku_gives_only_the_required_message(string? sku)
    {
        var request = new ProductRequest { Name = "Teclado", Sku = sku, Price = 1m, Stock = 0 };

        var error = Assert.Single(new ProductRequestValidator().Validate(request).Errors);

        Assert.Equal("Sku", error.PropertyName); // nome do C#: quem converte para "sku" é o filtro
        Assert.Equal("sku is required", error.ErrorMessage);
    }
}
