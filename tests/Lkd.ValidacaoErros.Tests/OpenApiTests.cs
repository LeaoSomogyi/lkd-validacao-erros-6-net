using System.Net;
using System.Text.Json;
using Lkd.ValidacaoErros.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Lkd.ValidacaoErros.Tests;

public sealed class OpenApiTests(ApiFactory factory, FluentApiFactory fluent)
    : IClassFixture<ApiFactory>, IClassFixture<FluentApiFactory>
{
    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/swagger-ui.css")]
    [InlineData("/swagger/swagger-ui-bundle.js")]
    [InlineData("/swagger/index.js")]
    public async Task Swagger_routes_respond_without_api_key(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Swagger_redirects_to_the_ui()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/swagger");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal("swagger/index.html", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Document_has_info_and_api_key_scheme()
    {
        using var document = await GetDocumentAsync(factory);
        var root = document.RootElement;

        var info = root.GetProperty("info");
        Assert.Equal("lkd-validacao-erros-6-net", info.GetProperty("title").GetString());
        Assert.Equal("v1", info.GetProperty("version").GetString());
        Assert.Contains(
            "https://github.com/LeaoSomogyi/lkd-validacao-erros-6-java",
            info.GetProperty("description").GetString());

        var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("ApiKey");
        Assert.Equal("apiKey", scheme.GetProperty("type").GetString());
        Assert.Equal("header", scheme.GetProperty("in").GetString());
        Assert.Equal("X-Api-Key", scheme.GetProperty("name").GetString());

        Assert.False(root.TryGetProperty("security", out _), "Não pode haver segurança global.");
    }

    [Fact]
    public async Task Only_operations_with_RequireApiKey_have_security()
    {
        using var document = await GetDocumentAsync(factory);

        var secured = new List<string>();
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var operation in path.Value.EnumerateObject())
            {
                if (!operation.Value.TryGetProperty("security", out var security))
                {
                    continue;
                }

                // Confere o CONTEÚDO: uma referência não resolvida vira "security": [{}].
                var requirement = Assert.Single(security.EnumerateArray());
                Assert.True(requirement.TryGetProperty("ApiKey", out _), $"security vazio em {path.Name}");
                secured.Add($"{operation.Name.ToUpperInvariant()} {path.Name}");
            }
        }

        Assert.Equal(
            new[] { "DELETE /api/products/{id}", "POST /api/products", "PUT /api/products/{id}" },
            secured.Order(StringComparer.Ordinal));
    }

    /// <summary>Cada operação documenta os seus erros, e todo erro é <c>application/problem+json</c>.</summary>
    [Theory]
    [InlineData("/api/products", "get", "200 400")]
    [InlineData("/api/products", "post", "201 400 401 409 415")]
    [InlineData("/api/products/{id}", "get", "200 404")]
    [InlineData("/api/products/{id}", "put", "200 400 401 404 409 415")]
    [InlineData("/api/products/{id}", "delete", "204 401 404")]
    [InlineData("/api/errors/boom", "get", "500")]
    public async Task Operations_document_their_errors(string path, string method, string expected)
    {
        using var document = await GetDocumentAsync(factory);
        var responses = document.RootElement
            .GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses")
            .EnumerateObject()
            .ToList();

        Assert.Equal(expected.Split(' '), responses.Select(r => r.Name).Order(StringComparer.Ordinal));

        foreach (var response in responses.Where(r => r.Name != "204"))
        {
            var isError = string.CompareOrdinal(response.Name, "400") >= 0;
            var content = Assert.Single(response.Value.GetProperty("content").EnumerateObject());
            Assert.Equal(isError ? "application/problem+json" : "application/json", content.Name);

            if (isError)
            {
                var schema = content.Value.GetProperty("schema").GetProperty("$ref").GetString();
                Assert.EndsWith(response.Name == "400" ? "/ValidationProblemDetails" : "/ProblemDetails", schema);
            }
        }
    }

    /// <summary>
    /// As regras chegam ao documento sem uma linha de configuração, e nos DOIS motores: o gerador lê os atributos do DTO,
    /// que continuam lá no modo FluentValidation (só a validação deles é desligada).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProductRequest_schema_carries_the_validation_rules(bool useFluent)
    {
        using var document = await GetDocumentAsync(useFluent ? fluent : factory);
        var properties = document.RootElement
            .GetProperty("components").GetProperty("schemas")
            .GetProperty("ProductRequest").GetProperty("properties");

        AssertProperty(properties, "name", "string", "\"Teclado\"");
        AssertProperty(properties, "sku", "string", "\"KB-001\"");
        AssertProperty(properties, "price", "number", "199.90");
        AssertProperty(properties, "stock", "integer", "10");

        Assert.Equal(100, properties.GetProperty("name").GetProperty("maxLength").GetInt32());
        Assert.Equal("^[A-Z0-9-]{3,20}$", properties.GetProperty("sku").GetProperty("pattern").GetString());
        Assert.Equal(0m, properties.GetProperty("price").GetProperty("exclusiveMinimum").GetDecimal());
        Assert.False(properties.GetProperty("price").TryGetProperty("minimum", out _));
        Assert.Equal(0, properties.GetProperty("stock").GetProperty("minimum").GetInt32());
        Assert.Equal(100000, properties.GetProperty("stock").GetProperty("maximum").GetInt32());
    }

    [Fact]
    public async Task Limit_parameter_carries_range_and_default()
    {
        using var document = await GetDocumentAsync(factory);
        var get = document.RootElement.GetProperty("paths").GetProperty("/api/products").GetProperty("get");

        var limit = Assert.Single(get.GetProperty("parameters").EnumerateArray());
        Assert.Equal("limit", limit.GetProperty("name").GetString());
        Assert.Equal("query", limit.GetProperty("in").GetString());

        var schema = limit.GetProperty("schema");
        Assert.Equal(1, schema.GetProperty("minimum").GetInt32());
        Assert.Equal(100, schema.GetProperty("maximum").GetInt32());
        Assert.Equal(20, schema.GetProperty("default").GetInt32());
    }

    [Fact]
    public async Task Document_lists_the_api_endpoints_but_not_swagger_itself()
    {
        using var document = await GetDocumentAsync(factory);

        Assert.Equal(
            new[] { "/api/errors/boom", "/api/products", "/api/products/{id}", "/api/validation", "/health" },
            document.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    private static void AssertProperty(JsonElement properties, string name, string type, string rawExample)
    {
        var property = properties.GetProperty(name);
        Assert.Equal(type, property.GetProperty("type").GetString());
        Assert.Equal(rawExample, Assert.Single(property.GetProperty("examples").EnumerateArray()).GetRawText());
    }

    private static async Task<JsonDocument> GetDocumentAsync(ApiFactory api) =>
        JsonDocument.Parse(await api.CreateClient().GetStringAsync("/openapi/v1.json"));
}
