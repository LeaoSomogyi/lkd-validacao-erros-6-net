using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Lkd.ValidacaoErros.Api.Validation;

/// <summary>
/// O <c>@Digits(integer, fraction)</c> do Bean Validation, À MÃO: o DataAnnotations não tem equivalente.
/// (O FluentValidation tem: <c>PrecisionScale</c>.)
/// </summary>
/// <remarks>
/// Zeros à direita não contam: <c>199.900</c> passa com 2 casas, <c>0.001</c> não. <c>null</c> é válido, como em todo
/// atributo do DataAnnotations: quem cobra presença é o <c>[Required]</c>. No Java a anotação vem pronta, mas o
/// repo irmão troca o validador dela, porque o padrão conta os zeros à direita de um <c>BigDecimal</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class DecimalDigitsAttribute(int integerDigits, int fractionDigits) : ValidationAttribute
{
    public int IntegerDigits { get; } = integerDigits;

    public int FractionDigits { get; } = fractionDigits;

    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return true;
        }

        var number = Math.Abs(Convert.ToDecimal(value, CultureInfo.InvariantCulture));

        // Arredondar só não muda o valor se não havia dígito significativo depois da última casa permitida.
        return decimal.Truncate(number) < (decimal)Math.Pow(10, IntegerDigits)
            && decimal.Round(number, FractionDigits) == number;
    }
}
