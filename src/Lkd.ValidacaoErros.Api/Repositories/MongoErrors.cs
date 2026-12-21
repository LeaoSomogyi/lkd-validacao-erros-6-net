using MongoDB.Driver;

namespace Lkd.ValidacaoErros.Api.Repositories;

/// <summary>
/// "Este erro do Mongo é de chave duplicada?" (código 11000, <c>E11000 duplicate key error</c>). O mesmo problema chega
/// com dois tipos diferentes: <see cref="MongoWriteException"/> ao gravar um documento e
/// <see cref="MongoCommandException"/> ao criar um índice único sobre dados que já repetem.
/// </summary>
public static class MongoErrors
{
    private const int DuplicateKeyCode = 11000;

    public static bool IsDuplicateKey(MongoWriteException exception) => IsDuplicateKey(exception.WriteError?.Category);

    /// <summary>Separado porque o <c>WriteError</c> não tem construtor público: é por aqui que o teste unitário entra.</summary>
    public static bool IsDuplicateKey(ServerErrorCategory? category) => category == ServerErrorCategory.DuplicateKey;

    public static bool IsDuplicateKey(MongoCommandException exception) =>
        exception.Code == DuplicateKeyCode || exception.Message.Contains("E11000", StringComparison.Ordinal);
}
