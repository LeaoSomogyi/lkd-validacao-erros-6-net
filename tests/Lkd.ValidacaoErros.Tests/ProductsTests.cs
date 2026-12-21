using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.ValidacaoErros.Tests.Infrastructure;
using static Lkd.ValidacaoErros.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>CRUD e peça 4 (404 e 409). Cada teste usa os seus SKUs: o repository em memória é da classe inteira.</summary>
public sealed class ProductsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_returns_UP()
    {
        var health = await factory.CreateClient().GetFromJsonAsync<HealthDto>("/health");

        Assert.Equal(new HealthDto("UP", "aspnetcore-10"), health);
    }

    [Fact]
    public async Task Crud_happy_path_preserves_decimal_scale_and_millis()
    {
        var client = factory.CreateClientWithKey();

        // CREATE
        var createResponse = await client.PostAsync("/api/products", TestJson.Product("CRUD-1"));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(created);
        Assert.Equal(24, created.Id.Length); // ObjectId hex
        Assert.Equal(ApiFactory.FixedNow.UtcDateTime, created.CreatedAt);
        Assert.EndsWith($"/api/products/{created.Id}", createResponse.Headers.Location?.ToString());

        // READ: createdAt em ms, terminando em Z, e a ESCALA do decimal preservada (199.90, não 199.9).
        var raw = await client.GetStringAsync($"/api/products/{created.Id}");
        Assert.Contains("\"createdAt\":\"2026-12-21T12:00:00.123Z\"", raw);
        Assert.Contains("\"price\":199.90", raw);

        // UPDATE
        var updateResponse = await client.PutAsync(
            $"/api/products/{created.Id}",
            TestJson.Product("CRUD-1", "Teclado Mecânico", 349.90m, 5));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ProductDto>();
        Assert.Equal(created with { Name = "Teclado Mecânico", Price = 349.90m, Stock = 5 }, updated);

        // DELETE
        var deleteResponse = await client.DeleteAsync($"/api/products/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        await AssertProductNotFound(await client.DeleteAsync($"/api/products/{created.Id}"), created.Id);
    }

    [Theory]
    [InlineData("000000000000000000000000")] // ObjectId válido, inexistente
    [InlineData("nao-e-objectid")]           // id inválido => 404 também
    public async Task Unknown_product_returns_404(string id)
    {
        var client = factory.CreateClientWithKey();

        await AssertProductNotFound(await client.GetAsync($"/api/products/{id}"), id);
        await AssertProductNotFound(await client.PutAsync($"/api/products/{id}", TestJson.Product("UNKNOWN-1")), id);
        await AssertProductNotFound(await client.DeleteAsync($"/api/products/{id}"), id);
    }

    [Fact]
    public async Task Post_with_existing_sku_returns_409()
    {
        var client = factory.CreateClientWithKey();
        await CreateAsync(client, "DUP-POST");

        var response = await client.PostAsync("/api/products", TestJson.Product("DUP-POST", "Outro"));

        await AssertDuplicateSku(response, "DUP-POST");
    }

    [Fact]
    public async Task Put_to_the_sku_of_another_product_returns_409()
    {
        var client = factory.CreateClientWithKey();
        await CreateAsync(client, "DUP-PUT-A");
        var other = await CreateAsync(client, "DUP-PUT-B");

        var response = await client.PutAsync($"/api/products/{other.Id}", TestJson.Product("DUP-PUT-A"));

        await AssertDuplicateSku(response, "DUP-PUT-A");
    }

    [Fact]
    public async Task Put_keeping_its_own_sku_returns_200()
    {
        var client = factory.CreateClientWithKey();
        var product = await CreateAsync(client, "SAME-SKU");

        var response = await client.PutAsync($"/api/products/{product.Id}", TestJson.Product("SAME-SKU", "Teclado 2"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<ProductDto> CreateAsync(HttpClient client, string sku)
    {
        var response = await client.PostAsync("/api/products", TestJson.Product(sku));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProductDto>())!;
    }

    private static async Task AssertProductNotFound(HttpResponseMessage response, string id)
    {
        var root = await AssertProblem(response, HttpStatusCode.NotFound, "Product not found");
        Assert.Equal($"Product '{id}' was not found.", root.GetProperty("detail").GetString());
    }

    private static async Task AssertDuplicateSku(HttpResponseMessage response, string sku)
    {
        JsonElement root = await AssertProblem(response, HttpStatusCode.Conflict, "SKU already exists");
        Assert.Equal($"A product with SKU '{sku}' already exists.", root.GetProperty("detail").GetString());
        Assert.Equal(sku, root.GetProperty("sku").GetString());
    }
}

/// <summary>Classe à parte: conta os produtos, então precisa de um repository só dela.</summary>
public sealed class ProductListTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary><c>limit</c> ausente ou vazio vale 20; a lista sai em ordem de id.</summary>
    [Fact]
    public async Task Limit_defaults_to_20_and_caps_the_list()
    {
        var client = factory.CreateClientWithKey();
        for (var i = 0; i < 25; i++)
        {
            var response = await client.PostAsync("/api/products", TestJson.Product($"LIST-{i}"));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        var ids = await IdsAsync(client, "/api/products");
        Assert.Equal(20, ids.Length);
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);

        Assert.Equal(ids, await IdsAsync(client, "/api/products?limit="));
        Assert.Equal(ids[..1], await IdsAsync(client, "/api/products?limit=1"));
        Assert.Equal(25, (await IdsAsync(client, "/api/products?limit=100")).Length);
    }

    private static async Task<string[]> IdsAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<ProductDto[]>(path))!.Select(product => product.Id).ToArray();
}
