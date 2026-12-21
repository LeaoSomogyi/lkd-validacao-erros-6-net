namespace Lkd.ValidacaoErros.Tests.Infrastructure;

/// <summary>Os casos de referência da série, iguais aos do smoke e aos do repo Java (mesmos corpos, mesmas mensagens).</summary>
public static class ReferenceCases
{
    private const string SkuFormat = "sku must be 3 to 20 characters: A-Z, 0-9 or '-'";
    private const string PriceDigits = "price must have at most 6 integer digits and 2 decimals";
    private const string StockRange = "stock must be between 0 and 100000";

    /// <summary>Corpo inválido -> o campo <c>errors</c> esperado.</summary>
    private static readonly (string Name, string Body, string Errors)[] Cases =
    [
        ("caso 1: vazios e negativos",
            """{"name":"","sku":"","price":0,"stock":-1}""",
            $$"""{"name":["name is required"],"price":["price must be greater than 0"],"sku":["sku is required"],"stock":["{{StockRange}}"]}"""),

        ("caso 2: corpo vazio {}",
            "{}",
            """{"name":["name is required"],"price":["price is required"],"sku":["sku is required"],"stock":["stock is required"]}"""),

        ("caso 3: tamanho, formato, dígitos, faixa",
            $$"""{"name":"{{new string('a', 101)}}","sku":"kb 1","price":1234567.891,"stock":100001}""",
            $$"""{"name":["name must have at most 100 characters"],"price":["{{PriceDigits}}"],"sku":["{{SkuFormat}}"],"stock":["{{StockRange}}"]}"""),

        ("caso 4: só espaços (sku com duas mensagens, sem duplicar)",
            """{"name":"   ","sku":"   ","price":-1,"stock":0}""",
            $$"""{"name":["name is required"],"price":["price must be greater than 0"],"sku":["sku is required","{{SkuFormat}}"]}"""),

        ("caso 5: três casas decimais",
            """{"name":"Teclado","sku":"KB-001","price":0.001,"stock":0}""",
            $$"""{"price":["{{PriceDigits}}"]}"""),

        // Fora da tabela da spec: bordas em que os dois motores poderiam divergir.
        ("sku com quebra de linha no fim",
            """{"name":"Teclado","sku":"KB-001\n","price":1,"stock":0}""",
            $$"""{"sku":["{{SkuFormat}}"]}"""),

        ("7 dígitos inteiros e 1 decimal (8 dígitos ao todo)",
            """{"name":"Teclado","sku":"KB-001","price":1234567.8,"stock":0}""",
            $$"""{"price":["{{PriceDigits}}"]}"""),

        ("preço negativo com decimais demais (duas mensagens)",
            """{"name":"Teclado","sku":"KB-001","price":-0.001,"stock":0}""",
            $$"""{"price":["price must be greater than 0","{{PriceDigits}}"]}"""),
    ];

    public static readonly string[] Engines = ["data-annotations", "fluent-validation"];

    /// <summary>Cada caso nos DOIS motores.</summary>
    public static TheoryData<string, string, string, string> Invalid
    {
        get
        {
            var data = new TheoryData<string, string, string, string>();
            foreach (var engine in Engines)
            {
                foreach (var (name, body, errors) in Cases)
                {
                    data.Add(engine, name, body, errors);
                }
            }

            return data;
        }
    }
}
