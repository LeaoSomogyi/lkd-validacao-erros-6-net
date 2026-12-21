using System.Net;
using System.Net.Http.Json;
using Lkd.ValidacaoErros.Tests.Infrastructure;
using static Lkd.ValidacaoErros.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>
/// Peças 1 a 3, sempre nos DOIS motores: mesmas regras, mesmas mensagens, mesmo ProblemDetails.
/// </summary>
public sealed class ValidationTests(ApiFactory dataAnnotations, FluentApiFactory fluent)
    : IClassFixture<ApiFactory>, IClassFixture<FluentApiFactory>
{
    private ApiFactory Factory(string engine) => engine == "fluent-validation" ? fluent : dataAnnotations;

    [Theory]
    [InlineData("data-annotations")]
    [InlineData("fluent-validation")]
    public async Task Engine_is_exposed(string engine)
    {
        var response = await Factory(engine).CreateClient().GetFromJsonAsync<EngineDto>("/api/validation");

        Assert.Equal(engine, response?.Engine);
    }

    /// <remarks>
    /// No motor FluentValidation, o caso 4 também prova que os DataAnnotations do DTO ficaram de fora: se os dois
    /// rodassem, o MVC responderia antes, ou as mensagens sairiam repetidas.
    /// </remarks>
    [Theory]
    [MemberData(nameof(ReferenceCases.Invalid), MemberType = typeof(ReferenceCases))]
    public async Task Post_with_invalid_body_returns_400_with_errors(string engine, string caseName, string body, string errors)
    {
        Assert.NotEmpty(caseName);
        var client = Factory(engine).CreateClientWithKey();

        var response = await client.PostAsync("/api/products", TestJson.Body(body));

        await AssertValidationProblem(response, errors);
    }

    [Theory]
    [InlineData("data-annotations")]
    [InlineData("fluent-validation")]
    public async Task Case_6_trailing_zeros_are_valid(string engine)
    {
        var client = Factory(engine).CreateClientWithKey();

        var response = await client.PostAsync(
            "/api/products",
            TestJson.Body("""{"name":"Teclado","sku":"KB-001","price":199.900,"stock":0}"""));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("data-annotations")]
    [InlineData("fluent-validation")]
    public async Task Boundaries_are_valid(string engine)
    {
        var client = Factory(engine).CreateClientWithKey();
        var name = new string('a', 100);

        var max = await client.PostAsync("/api/products", TestJson.Product("ABCDEFGHIJ-123456789", name, 999999.99m, 100000));
        var min = await client.PostAsync("/api/products", TestJson.Product("A-1", "b", 0.01m, 0));

        Assert.Equal(HttpStatusCode.Created, max.StatusCode);
        Assert.Equal(HttpStatusCode.Created, min.StatusCode);
    }

    [Theory]
    [InlineData("data-annotations")]
    [InlineData("fluent-validation")]
    public async Task Put_with_invalid_body_returns_400_with_errors(string engine)
    {
        var client = Factory(engine).CreateClientWithKey();

        // Validação antes da busca: o produto nem existe e a resposta é 400, não 404.
        var response = await client.PutAsync(
            "/api/products/665f1f77bcf86cd799439011",
            TestJson.Body("""{"name":"Teclado","sku":"x","price":1,"stock":1}"""));

        await AssertValidationProblem(response, """{"sku":["sku must be 3 to 20 characters: A-Z, 0-9 or '-'"]}""");
    }

    /// <summary>O <c>[Range]</c> do <c>limit</c> é DataAnnotations e precisa valer também no modo FluentValidation.</summary>
    [Theory]
    [InlineData("data-annotations", "0")]
    [InlineData("data-annotations", "101")]
    [InlineData("data-annotations", "-1")]
    [InlineData("fluent-validation", "0")]
    [InlineData("fluent-validation", "101")]
    [InlineData("fluent-validation", "-1")]
    public async Task Limit_out_of_range_returns_400_with_errors_limit(string engine, string limit)
    {
        var response = await Factory(engine).CreateClient().GetAsync($"/api/products?limit={limit}");

        await AssertValidationProblem(response, """{"limit":["limit must be between 1 and 100"]}""");
    }

    [Theory]
    [InlineData("data-annotations")]
    [InlineData("fluent-validation")]
    public async Task Limit_not_numeric_returns_400(string engine)
    {
        var response = await Factory(engine).CreateClient().GetAsync("/api/products?limit=abc");

        // Corpo livre pela spec; no .NET o erro de binding também entra no ModelState, com a chave "limit".
        var root = await AssertProblem(response, HttpStatusCode.BadRequest, ValidationTitle);
        Assert.True(root.GetProperty("errors").TryGetProperty("limit", out _), root.ToString());
    }

    /// <summary>Peça 5: o corpo nem chega a virar um ProductRequest.</summary>
    [Theory]
    [InlineData("data-annotations", """{"name":""")]
    [InlineData("data-annotations", """{"name":"Teclado","sku":"KB-001","price":"abc","stock":1}""")]
    [InlineData("data-annotations", """{"name":"Teclado","sku":"KB-001","price":1,"stock":1.5}""")]
    [InlineData("data-annotations", "[]")]
    [InlineData("data-annotations", "null")]
    [InlineData("data-annotations", "")]
    [InlineData("fluent-validation", """{"name":""")]
    [InlineData("fluent-validation", """{"name":"Teclado","sku":"KB-001","price":"abc","stock":1}""")]
    [InlineData("fluent-validation", """{"name":"Teclado","sku":"KB-001","price":1,"stock":1.5}""")]
    [InlineData("fluent-validation", "[]")]
    [InlineData("fluent-validation", "null")]
    [InlineData("fluent-validation", "")]
    public async Task Unreadable_body_returns_Invalid_JSON_without_errors(string engine, string body)
    {
        var response = await Factory(engine).CreateClientWithKey().PostAsync("/api/products", TestJson.Body(body));

        await AssertInvalidJson(response);
    }
}
