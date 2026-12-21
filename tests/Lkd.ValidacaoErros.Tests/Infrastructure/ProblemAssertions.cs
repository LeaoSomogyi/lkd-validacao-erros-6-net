using System.Net;
using System.Text.Json;

namespace Lkd.ValidacaoErros.Tests.Infrastructure;

public static class ProblemAssertions
{
    public const string ValidationTitle = "One or more validation errors occurred.";
    public const string ValidationDetail = "See the 'errors' field for details.";
    public const string InvalidJsonDetail = "The request body is not valid JSON for this endpoint.";

    /// <summary>
    /// Valida o "esqueleto" comum de TODO erro da API (o mesmo <c>problem()</c> do smoke, com o <c>type</c> exato) e
    /// devolve o JSON. O <c>correlationId</c> do corpo precisa ser igual ao header <c>X-Correlation-Id</c>.
    /// </summary>
    public static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode expected, string title)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Esperado {(int)expected}, veio {(int)response.StatusCode}: {raw}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement.Clone();

        Assert.Equal((int)expected, root.GetProperty("status").GetInt32());
        Assert.Equal(title, root.GetProperty("title").GetString());
        Assert.Equal(TypeOf(expected), root.GetProperty("type").GetString());
        Assert.Equal(response.RequestMessage!.RequestUri!.AbsolutePath, root.GetProperty("instance").GetString());

        var correlationId = Assert.Single(response.Headers.GetValues("X-Correlation-Id"));
        Assert.NotEmpty(correlationId);
        Assert.Equal(correlationId, root.GetProperty("correlationId").GetString());

        return root;
    }

    /// <summary>
    /// O 400 de validação completo. <paramref name="expected"/>: o JSON do campo <c>errors</c>, já com chaves e mensagens
    /// em ordem alfabética, que é como a API responde.
    /// </summary>
    public static async Task AssertValidationProblem(HttpResponseMessage response, string expected)
    {
        var root = await AssertProblem(response, HttpStatusCode.BadRequest, ValidationTitle);

        Assert.Equal(ValidationDetail, root.GetProperty("detail").GetString());

        using var expectedJson = JsonDocument.Parse(expected);
        Assert.Equal(Flatten(expectedJson.RootElement), Flatten(root.GetProperty("errors")));
    }

    /// <summary>O 400 "Invalid JSON": sem <c>errors</c>.</summary>
    public static async Task AssertInvalidJson(HttpResponseMessage response)
    {
        var root = await AssertProblem(response, HttpStatusCode.BadRequest, "Invalid JSON");

        Assert.Equal(InvalidJsonDetail, root.GetProperty("detail").GetString());
        Assert.False(root.TryGetProperty("errors", out _), root.ToString());
    }

    // ["name: name is required", ...] na ordem em que aparecem (a ordem faz parte do contrato).
    private static string[] Flatten(JsonElement errors) =>
        errors.EnumerateObject()
            .SelectMany(field => field.Value.EnumerateArray().Select(message => $"{field.Name}: {message.GetString()}"))
            .ToArray();

    private static string TypeOf(HttpStatusCode status) => "https://tools.ietf.org/html/rfc9110#section-" + (int)status switch
    {
        400 => "15.5.1",
        401 => "15.5.2",
        404 => "15.5.5",
        405 => "15.5.6",
        409 => "15.5.10",
        415 => "15.5.16",
        500 => "15.6.1",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
