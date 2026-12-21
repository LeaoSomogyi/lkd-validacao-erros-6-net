using System.Net;
using Lkd.ValidacaoErros.Api.Controllers;
using Lkd.ValidacaoErros.Tests.Infrastructure;
using static Lkd.ValidacaoErros.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>Peças 5 a 7: os erros do framework, o 500 e quem responde primeiro.</summary>
public sealed class ErrorTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Without_api_key_and_invalid_body_returns_401_not_400()
    {
        var response = await factory.CreateClient().PostAsync("/api/products", TestJson.Body("""{"name":""}"""));

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized, "Unauthorized");
        Assert.Equal("Missing X-Api-Key header.", root.GetProperty("detail").GetString());
    }

    /// <summary>O authorization filter roda antes de tudo que lê o corpo: ganha também do JSON quebrado e do 415.</summary>
    [Theory]
    [InlineData("""{"name":""", "application/json")]
    [InlineData("oi", "text/plain")]
    public async Task Without_api_key_the_body_is_never_read(string body, string contentType)
    {
        var response = await factory.CreateClient().PostAsync("/api/products", TestJson.Body(body, contentType));

        await AssertProblem(response, HttpStatusCode.Unauthorized, "Unauthorized");
    }

    [Fact]
    public async Task Wrong_api_key_returns_401()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "chave-errada");

        var response = await client.PostAsync("/api/products", TestJson.Product("WRONG-KEY"));

        var root = await AssertProblem(response, HttpStatusCode.Unauthorized, "Unauthorized");
        Assert.Equal("Invalid X-Api-Key header.", root.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Text_plain_returns_415()
    {
        var response = await factory.CreateClientWithKey().PostAsync("/api/products", TestJson.Body("oi", "text/plain"));

        await AssertProblem(response, HttpStatusCode.UnsupportedMediaType, "Unsupported Media Type");
    }

    /// <summary>O roteamento responde antes dos filtros: com ou sem chave é 405.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Patch_returns_405_with_Allow(bool withKey)
    {
        var client = withKey ? factory.CreateClientWithKey() : factory.CreateClient();

        var response = await client.PatchAsync("/api/products/665f1f77bcf86cd799439011", TestJson.Body("{}"));

        await AssertProblem(response, HttpStatusCode.MethodNotAllowed, "Method Not Allowed");
        // O HttpClient guarda o Allow nos headers do conteúdo.
        Assert.Equal(new[] { "DELETE", "GET", "PUT" }, response.Content.Headers.Allow.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Unknown_route_returns_404()
    {
        var response = await factory.CreateClient().GetAsync("/api/nada");

        await AssertProblem(response, HttpStatusCode.NotFound, "Not Found");
    }

    [Fact]
    public async Task Unhandled_exception_returns_500_without_leaking_the_message()
    {
        var response = await factory.CreateClient().GetAsync("/api/errors/boom");

        var root = await AssertProblem(response, HttpStatusCode.InternalServerError, "Internal Server Error");
        Assert.Equal("An unexpected error occurred.", root.GetProperty("detail").GetString());

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ErrorsController.BoomMessage, raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
    }

    [Theory]
    [InlineData("/api/products?limit=0")]                       // MVC (ProblemDetailsFactory)
    [InlineData("/api/products/665f1f77bcf86cd799439011")]      // exceção de domínio (IProblemDetailsService)
    [InlineData("/api/nada")]                                   // UseStatusCodePages
    [InlineData("/api/errors/boom")]                            // exceção não tratada
    public async Task Correlation_id_from_the_client_goes_to_header_and_body(string path)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "test-123");

        var response = await client.GetAsync(path);

        Assert.Equal("test-123", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
        Assert.Contains("\"correlationId\":\"test-123\"", await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Sem o <c>AdditionalMetadata</c> no <c>GlobalExceptionHandler</c>, este 404 sairia com o title genérico
    /// "Not Found": o writer padrão do ProblemDetails se recusa a escrever JSON para quem não o aceita.
    /// </summary>
    [Fact]
    public async Task Domain_error_is_problem_json_even_when_the_client_does_not_accept_json()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Accept.ParseAdd("application/xml");

        var response = await client.GetAsync("/api/products/665f1f77bcf86cd799439011");

        await AssertProblem(response, HttpStatusCode.NotFound, "Product not found");
    }
}
