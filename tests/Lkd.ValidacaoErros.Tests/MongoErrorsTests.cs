using System.Net;
using Lkd.ValidacaoErros.Api.Repositories;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Lkd.ValidacaoErros.Tests;

/// <summary>Peça 5: o classificador "é duplicidade?" e a definição do índice. O caminho real fica com o smoke, no Docker.</summary>
public sealed class MongoErrorsTests
{
    [Fact]
    public void Only_the_DuplicateKey_category_is_a_duplicate()
    {
        Assert.True(MongoErrors.IsDuplicateKey(ServerErrorCategory.DuplicateKey));
        Assert.False(MongoErrors.IsDuplicateKey(ServerErrorCategory.Uncategorized));
        Assert.False(MongoErrors.IsDuplicateKey(ServerErrorCategory.ExecutionTimeout));
        Assert.False(MongoErrors.IsDuplicateKey((ServerErrorCategory?)null)); // só writeConcernError, sem writeError
    }

    [Theory]
    [InlineData(11000, "Index build failed: E11000 duplicate key error collection: lkd.products index: sku_unique", true)]
    [InlineData(85, "Index already exists with a different name: outro", false)]       // IndexOptionsConflict: derruba o startup
    [InlineData(86, "An existing index has the same name as the requested index", false)] // IndexKeySpecsConflict
    public void Index_creation_error_is_classified_by_code(int code, string message, bool duplicate)
    {
        var exception = new MongoCommandException(
            new ConnectionId(new ServerId(new ClusterId(1), new DnsEndPoint("localhost", 27017))),
            $"Command createIndexes failed: {message}.",
            new BsonDocument("createIndexes", "products"),
            new BsonDocument { { "ok", 0 }, { "code", code }, { "errmsg", message } });

        Assert.Equal(duplicate, MongoErrors.IsDuplicateKey(exception));
    }

    [Fact]
    public void Sku_index_definition_matches_the_Java_repo()
    {
        Assert.Equal("sku_unique", ProductIndexInitializer.SkuIndex.Options.Name);
        Assert.True(ProductIndexInitializer.SkuIndex.Options.Unique);
    }
}
