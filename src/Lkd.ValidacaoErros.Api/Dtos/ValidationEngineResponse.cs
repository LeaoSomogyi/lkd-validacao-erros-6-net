namespace Lkd.ValidacaoErros.Api.Dtos;

/// <summary><c>{"engine":"data-annotations"}</c> ou <c>{"engine":"fluent-validation"}</c> (no repo Java: <c>"bean-validation"</c>).</summary>
public sealed record ValidationEngineResponse(string Engine);
