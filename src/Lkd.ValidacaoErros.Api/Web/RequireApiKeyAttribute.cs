using Microsoft.AspNetCore.Mvc;

namespace Lkd.ValidacaoErros.Api.Web;

/// <summary>
/// A action exige o header <c>X-Api-Key</c>. O <see cref="TypeFilterAttribute"/> cria o
/// <see cref="ApiKeyAuthorizationFilter"/> com as dependências vindas do container. O OpenAPI usa o mesmo atributo para
/// saber quais operações têm cadeado.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequireApiKeyAttribute() : TypeFilterAttribute(typeof(ApiKeyAuthorizationFilter));
