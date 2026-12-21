using System.Globalization;
using System.Net.Http.Headers;
using System.Text;

namespace Lkd.ValidacaoErros.Tests.Infrastructure;

// DTOs do lado do "cliente" — propositalmente independentes dos DTOs da API,
// para que os testes validem o CONTRATO JSON e não a classe C#.

public sealed record ProductDto(string Id, string Name, string Sku, decimal Price, int Stock, DateTime CreatedAt);

public sealed record HealthDto(string Status, string Stack);

public sealed record EngineDto(string Engine);

public static class TestJson
{
    /// <summary>Corpo CRU (o teste controla cada byte: campo ausente, JSON quebrado, 199.900).</summary>
    public static StringContent Body(string body, string contentType = "application/json")
    {
        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }

    public static StringContent Product(string sku, string name = "Teclado", decimal price = 199.90m, int stock = 10) =>
        Body(string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"name":"{{name}}","sku":"{{sku}}","price":{{price}},"stock":{{stock}}}"""));
}
