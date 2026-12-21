# lkd-validacao-erros-6-net — Validação e tratamento de erros no ASP.NET Core 10 (DataAnnotations e FluentValidation)

[![CI](https://github.com/LeaoSomogyi/lkd-validacao-erros-6-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-validacao-erros-6-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![FluentValidation 12.2](https://img.shields.io/badge/FluentValidation-12.2.0-0A7BBB)
![RFC 9457](https://img.shields.io/badge/ProblemDetails-RFC%209457-555555)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #6: validação e tratamento de erros**.

As duas stacks validam a entrada com anotações e devolvem erros no mesmo padrão, o **ProblemDetails (RFC 9457)**. O que
muda é o pedaço que cada uma deixa para você escrever:

- **O .NET entrega pronto o 400 com a lista de campos**, e pede código para traduzir as **suas** exceções.
- **O Spring deixa a exceção carregar o próprio erro**, e pede código para montar a lista de campos.
- **O FluentValidation** é a terceira via: as regras saem do DTO e viram uma classe, que você liga no MVC à mão. Aqui ele
  é uma chave de configuração, e a resposta HTTP é a mesma com um ou com o outro.

Repos:

- Este repo (.NET 10): <https://github.com/LeaoSomogyi/lkd-validacao-erros-6-net>
- Repo irmão (Java 25 / Spring Boot 4.2 / Bean Validation): <https://github.com/LeaoSomogyi/lkd-validacao-erros-6-java>
- Repo central da série: <https://github.com/LeaoSomogyi/lkd-java-vs-net-posts>

---

## Sumário

1. [O que este repo demonstra](#1-o-que-este-repo-demonstra)
2. [Arquitetura](#2-arquitetura)
3. [Como rodar](#3-como-rodar)
4. [Tour pelo código](#4-tour-pelo-código)
5. [As regras, nos três jeitos](#5-as-regras-nos-três-jeitos)
6. [DataAnnotations ou FluentValidation?](#6-dataannotations-ou-fluentvalidation)
7. [Quem responde primeiro?](#7-quem-responde-primeiro)
8. [Anatomia de um ProblemDetails](#8-anatomia-de-um-problemdetails)
9. [SKU duplicado sem corrida](#9-sku-duplicado-sem-corrida)
10. [Pegadinhas](#10-pegadinhas)
11. [Lado a lado com o Spring Boot](#11-lado-a-lado-com-o-spring-boot)
12. [O que o .NET não tem pronto (e tudo bem)](#12-o-que-o-net-não-tem-pronto-e-tudo-bem)
13. [Testes](#13-testes)
14. [Performance (k6)](#14-performance-k6)
15. [Estrutura de pastas](#15-estrutura-de-pastas)
16. [Licença](#16-licença)

---

## 1. O que este repo demonstra

1. **Validação declarativa** do corpo e de um parâmetro (`?limit=`), com DataAnnotations.
2. **Validação fluente**, com as mesmas regras e as mesmas mensagens, ligada por `App:Validation:Engine`.
3. **O formato do 400**: `errors` por campo, com mais de uma mensagem quando mais de uma regra falha.
4. **Exceção de domínio que vira resposta**: produto inexistente → 404, SKU duplicado → 409.
5. **Nenhum `try/catch` em controller.** Quem garante o SKU único é um índice do Mongo.
6. **Os erros do próprio framework no mesmo formato**: JSON quebrado (400), 401, 404 de rota, 405, 415 e 500.
7. **401 antes de 400.** Nos posts #1 a #5 o .NET respondia 400 a um POST sem chave e com corpo inválido, e o Java
   respondia 401. Neste post os dois respondem 401, e a [seção 7](#7-quem-responde-primeiro) mostra o que mudou.

Herdado dos posts anteriores: MVC + Repository sobre o MongoDB (documento **idêntico** ao do Java), correlation id em toda
resposta, Swagger/OpenAPI nativo, Central Package Management e k6.

## 2. Arquitetura

```mermaid
flowchart LR
    Client([Cliente HTTP])

    subgraph Pipeline["Middlewares, na ordem"]
        direction LR
        CID[CorrelationId] --> EH[UseExceptionHandler<br/>GlobalExceptionHandler] --> SCP[UseStatusCodePages] --> RT[Roteamento]
    end

    subgraph MVC["Filtros do MVC, na ordem"]
        direction LR
        AK[ApiKeyAuthorizationFilter] --> MB[Model binding +<br/>DataAnnotations] --> MS[ModelStateInvalidFilter<br/>InvalidModelStateResponse] --> FV["FluentValidationActionFilter<br/>(só no motor FluentValidation)"]
    end

    subgraph App["Aplicação"]
        PC[ProductsController] --> PS[ProductService] --> PR[MongoProductRepository]
    end

    DB[("MongoDB lkd.products<br/>índice único sku_unique")]

    Client --> CID
    RT --> AK
    FV --> PC
    PR --> DB
```

### Por onde passa um erro

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente
    participant M as Middlewares
    participant R as Roteamento
    participant A as Filtro da API key
    participant B as Model binding e validação
    participant P as Controller e service
    participant D as Repository e Mongo

    C->>M: requisição (o CorrelationId dá o id)
    M->>R: qual endpoint?
    R-->>M: nenhum: 404 vazio · método errado: 405 vazio + Allow
    Note over M: UseStatusCodePages escreve o corpo que faltava
    R->>A: endpoint encontrado
    A-->>C: 401 (o corpo nem foi lido)
    A->>B: chave certa
    B-->>C: 415 (não é JSON) · 400 Invalid JSON (JSON quebrado)
    B-->>C: 400 com errors (DataAnnotations ou FluentValidation)
    B->>P: ProductRequest válido
    P->>D: grava ou busca
    D-->>P: não achou → ProductNotFoundException · E11000 → DuplicateSkuException
    P-->>M: a exceção sobe (ninguém captura no caminho)
    Note over M: GlobalExceptionHandler: 404, 409 ou 500 genérico
    M-->>C: application/problem+json
```

Todas as setas que voltam para o cliente passam por **um gancho só**, o
[`ProblemDetailsCustomization`](src/Lkd.ValidacaoErros.Api/Web/ProblemDetailsCustomization.cs), que põe o `instance` e o
`correlationId`.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2).

```bash
docker compose up --build                                      # DataAnnotations (padrão)
VALIDATION_ENGINE=FluentValidation docker compose up --build   # FluentValidation, mesma API
```

Para trocar o motor com tudo no ar, sem reconstruir a imagem:

```bash
VALIDATION_ENGINE=FluentValidation docker compose up -d --force-recreate app
curl -s http://localhost:8082/api/validation     # {"engine":"fluent-validation"}
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento em <http://localhost:8082/openapi/v1.json>)
- MongoDB em `localhost:27017`. Porta ocupada? `MONGO_PORT=27018 docker compose up --build`
- API key: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.ValidacaoErros.Api`. O Mongo precisa estar
> no ar **antes** do app, porque o índice único é criado no startup.

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key`, confirme e feche a janela.
3. Em **POST /api/products**, **Try it out** → **Execute**. Execute de novo: o segundo é um 409.

### Todos os erros, com `curl`

```bash
BASE=http://localhost:8082
KEY='X-Api-Key: lkd-demo-key'
CT='Content-Type: application/json'

# 201
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'

# 409 "SKU already exists", com a extensão "sku" (é o mesmo POST de novo)
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":"Outro","sku":"KB-001","price":5,"stock":1}'

# 400 de validação, com os quatro campos em "errors"
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":"","sku":"","price":0,"stock":-1}'

# 400 de validação: o sku só com espaços quebra DUAS regras e traz as duas mensagens
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":"   ","sku":"   ","price":-1,"stock":0}'

# 400 de validação num parâmetro: errors.limit
curl -s "$BASE/api/products?limit=0"

# 400 "Invalid JSON", sem "errors": JSON quebrado, tipo errado, corpo vazio
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":'
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d '{"name":"Teclado","sku":"KB-002","price":"abc","stock":1}'
curl -s -X POST $BASE/api/products -H "$CT" -H "$KEY" -d ''

# 401: sem chave, mesmo com o corpo inválido
curl -s -X POST $BASE/api/products -H "$CT" -d '{"name":""}'

# 415
curl -s -X POST $BASE/api/products -H 'Content-Type: text/plain' -H "$KEY" -d 'oi'

# 404 de domínio ("Product not found"), 404 de rota ("Not Found") e 405 (veja o header Allow)
curl -s $BASE/api/products/000000000000000000000000
curl -s $BASE/api/nada
curl -s -i -X PATCH $BASE/api/products/000000000000000000000000

# 500 genérico: a mensagem da exceção fica no log, não na resposta
curl -s $BASE/api/errors/boom
docker compose logs app | grep boom
```

O [`scripts/smoke.sh`](scripts/smoke.sh) confere tudo isso e é o mesmo arquivo, byte a byte, do repo Java:
`BASE_URL=http://localhost:8082 ./scripts/smoke.sh`. Ele passa com qualquer um dos dois motores.

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| 1 | [`Dtos/ProductRequest.cs`](src/Lkd.ValidacaoErros.Api/Dtos/ProductRequest.cs) | As regras em atributos |
| 1 | [`Validation/DecimalDigitsAttribute.cs`](src/Lkd.ValidacaoErros.Api/Validation/DecimalDigitsAttribute.cs) | O `@Digits` do Bean Validation, à mão |
| 1 | [`Controllers/ProductsController.cs`](src/Lkd.ValidacaoErros.Api/Controllers/ProductsController.cs) | `[Range]` direto no parâmetro `limit`; nenhum `try/catch` |
| 2 | [`Validation/ProductRequestValidator.cs`](src/Lkd.ValidacaoErros.Api/Validation/ProductRequestValidator.cs) | As mesmas regras em código |
| 2 | [`Validation/FluentValidationActionFilter.cs`](src/Lkd.ValidacaoErros.Api/Validation/FluentValidationActionFilter.cs) | Liga o FluentValidation ao MVC, à mão |
| 2 | [`Validation/ValidationExtensions.cs`](src/Lkd.ValidacaoErros.Api/Validation/ValidationExtensions.cs) | Escolhe o motor e desliga os atributos do DTO no modo FluentValidation |
| 3 | [`Web/InvalidModelStateResponse.cs`](src/Lkd.ValidacaoErros.Api/Web/InvalidModelStateResponse.cs) | O 400: separa "JSON inválido" de "campos inválidos" |
| 4 | [`Domain/DuplicateSkuException.cs`](src/Lkd.ValidacaoErros.Api/Domain/DuplicateSkuException.cs) · [`ProductNotFoundException.cs`](src/Lkd.ValidacaoErros.Api/Domain/ProductNotFoundException.cs) | Exceções que não sabem nada de HTTP |
| 4 | [`Web/GlobalExceptionHandler.cs`](src/Lkd.ValidacaoErros.Api/Web/GlobalExceptionHandler.cs) | A tabela "exceção → ProblemDetails" |
| 5 | [`Repositories/ProductIndexInitializer.cs`](src/Lkd.ValidacaoErros.Api/Repositories/ProductIndexInitializer.cs) | Cria o índice `sku_unique` no startup |
| 5 | [`Repositories/MongoProductRepository.cs`](src/Lkd.ValidacaoErros.Api/Repositories/MongoProductRepository.cs) · [`MongoErrors.cs`](src/Lkd.ValidacaoErros.Api/Repositories/MongoErrors.cs) | Traduz o erro do driver em `DuplicateSkuException` |
| 6 | [`Program.cs`](src/Lkd.ValidacaoErros.Api/Program.cs) | A ordem dos middlewares de erro |
| 6 | [`Web/ProblemDetailsCustomization.cs`](src/Lkd.ValidacaoErros.Api/Web/ProblemDetailsCustomization.cs) | O gancho único: `instance` e `correlationId` |
| 7 | [`Web/ApiKeyAuthorizationFilter.cs`](src/Lkd.ValidacaoErros.Api/Web/ApiKeyAuthorizationFilter.cs) | A chave como authorization filter |
| extra | [`Configuration/AppOptions.cs`](src/Lkd.ValidacaoErros.Api/Configuration/AppOptions.cs) | A mesma validação, aplicada à configuração: chave em branco ou motor desconhecido e o app não sobe |

## 5. As regras, nos três jeitos

| Campo | Mensagem | DataAnnotations | FluentValidation | Bean Validation (Java) |
|---|---|---|---|---|
| `name` | `name is required` | `[Required]` | `NotEmpty()` | `@NotBlank` |
| `name` | `name must have at most 100 characters` | `[MaxLength(100)]` | `MaximumLength(100)` | `@Size(max = 100)` |
| `sku` | `sku is required` | `[Required]` | `NotEmpty()` | `@NotBlank` |
| `sku` | `sku must be 3 to 20 characters: A-Z, 0-9 or '-'` | `[RegularExpression]` | `Matches()` + `When()` | `@Pattern` |
| `price` | `price is required` | `[Required]` em `decimal?` | `NotNull()` | `@NotNull` |
| `price` | `price must be greater than 0` | `[Range(0d, double.MaxValue, MinimumIsExclusive = true)]` | `GreaterThan(0m)` | `@DecimalMin(value = "0", inclusive = false)` |
| `price` | `price must have at most 6 integer digits and 2 decimals` | **à mão:** `[DecimalDigits(6, 2)]` | `PrecisionScale(8, 2, true)` | `@Digits(integer = 6, fraction = 2)` + validador próprio (zeros à direita) |
| `stock` | `stock is required` | `[Required]` em `int?` | `NotNull()` | `@NotNull` |
| `stock` | `stock must be between 0 and 100000` | `[Range(0, 100000)]` | `InclusiveBetween(0, 100000)` | `@Min(0)` + `@Max(100000)` |
| `limit` | `limit must be between 1 and 100` | `[Range(1, 100)]` no parâmetro | não valida parâmetro primitivo: continua o `[Range]` | `@Min(1)` + `@Max(100)` no parâmetro |

Todas as regras rodam, e não só a primeira que falha: `{"sku":"   "}` devolve as duas mensagens do `sku`. Zeros à direita
não contam como casa decimal, então `199.900` passa e `0.001` não.

## 6. DataAnnotations ou FluentValidation?

Os dois resolvem. A diferença é **onde a regra mora**.

| | DataAnnotations | FluentValidation |
|---|---|---|
| Onde fica a regra | No próprio DTO | Numa classe separada (`AbstractValidator<T>`) |
| Ligação com o MVC | Pronta | À mão: [`FluentValidationActionFilter`](src/Lkd.ValidacaoErros.Api/Validation/FluentValidationActionFilter.cs) |
| Regra que depende de outro campo | `IValidatableObject` ou atributo próprio | `When`, `Unless`, `DependentRules` |
| Regra assíncrona | Não | `MustAsync` |
| Serviços na regra | `ValidationContext.GetService` | Construtor do validator |
| Teste sem HTTP | `Validator.TryValidateObject` | `new ProductRequestValidator().Validate(request)` |
| Mensagens padrão traduzidas | Você fornece os recursos | Já vêm com o pacote |
| OpenAPI | Lido sozinho pelo gerador nativo | **Não chega ao documento** |
| Dependência | Nenhuma | Um pacote NuGet |

Para regras de formato, como as deste repo, os atributos bastam. O FluentValidation começa a valer o pacote quando a
regra depende de outro campo, do estado ou de um serviço, ou quando o mesmo DTO tem regras diferentes por situação.

**E o Swagger?** O gerador lê os atributos: o schema `ProductRequest` sai com `maxLength`, `pattern`, `exclusiveMinimum` e
os limites do `stock` sem uma linha de configuração. O FluentValidation não aparece ali. Por isso este repo **mantém os
atributos** no DTO nos dois modos e, no modo FluentValidation, desliga só a **validação** deles. Num projeto real, com o
FluentValidation como única fonte, o schema teria de ser mantido à mão.

**Por que não usar o `FluentValidation.AspNetCore`?** Porque ele está
[depreciado](https://github.com/FluentValidation/FluentValidation/issues/1960). Ele se encaixava no pipeline de validação do
MVC, que é síncrono (regra com `MustAsync` não funcionava), era difícil de manter e escondia onde o validator rodava. Hoje há
três caminhos: chamar o validator no controller ou no service, escrever um filtro como o deste repo, ou usar um pacote da
comunidade, como o [SharpGrip.FluentValidation.AutoValidation](https://github.com/SharpGrip/FluentValidation.AutoValidation).

**E o `AddValidation()` do .NET 10?** É a validação nativa das **Minimal APIs**, que até então não tinham nenhuma. Com
Controllers, como nesta série, quem valida continua sendo o MVC.

## 7. Quem responde primeiro?

Quando a requisição tem mais de um problema, a resposta depende de quem roda antes. A ordem real:

| | ASP.NET Core (este repo) | Spring Boot (repo irmão) |
|---|---|---|
| 1 | Middlewares (`CorrelationId`, `UseExceptionHandler`, `UseStatusCodePages`) | `Filter` → `DispatcherServlet` |
| 2 | Roteamento: **404 de rota, 405** | `HandlerMapping`: **405** |
| 3 | Authorization filter: **401** | `HandlerInterceptor`: **401** |
| 4 | Model binding: **415, 400 Invalid JSON** | Leitura do corpo: **415, 400 Invalid JSON** |
| 5 | Validação: **400 com `errors`** | `@Valid`: **400 com `errors`** |
| 6 | Action → service → repository | Controller → service → repository |
| 7 | `IExceptionHandler`: **404, 409, 500** | `ErrorResponseException` / `@ExceptionHandler`: **404, 409, 500** |

O passo 3 é a novidade deste post. Até o #5, a chave era conferida num **action filter**. O MVC faz o model binding antes
dos action filters, e o `ModelStateInvalidFilter` do `[ApiController]` é um action filter com ordem `-2000`, então o 400
chegava antes do 401. Como **authorization filter**, a chave é conferida antes de o corpo ser lido:

```csharp
public sealed class RequireApiKeyAttribute() : TypeFilterAttribute(typeof(ApiKeyAuthorizationFilter));
```

Vale pela segurança também: quem não tem a chave não descobre as regras do endpoint, nem faz o servidor desserializar nada.

O **PATCH** é o contraexemplo: com ou sem chave dá 405, nos dois lados, porque o roteamento vem antes.

## 8. Anatomia de um ProblemDetails

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "See the 'errors' field for details.",
  "instance": "/api/products",
  "errors": {
    "name": ["name is required"],
    "price": ["price must be greater than 0"]
  },
  "traceId": "00-...",
  "correlationId": "..."
}
```

| Campo | O que é | De onde vem aqui | No Spring |
|---|---|---|---|
| `type` | URI que identifica o **tipo** do problema | Pronto: o framework preenche com a seção da RFC 9110 do status | `about:blank` por padrão; trocado num ponto só |
| `title` | Resumo do tipo, igual em toda ocorrência | Pronto pelo status; à mão nas exceções de domínio | Pronto pelo status, ou na própria exceção |
| `status` | O mesmo do HTTP | Pronto | Pronto |
| `detail` | O que houve **desta vez** | `InvalidModelStateResponse`, `GlobalExceptionHandler`, filtro da chave | Pronto em vários casos, ou na própria exceção |
| `instance` | Onde aconteceu (caminho, sem query string) | `CustomizeProblemDetails` | Pronto |
| `errors` | **Extensão:** mensagens por campo | Pronto no `[ApiController]` | À mão |
| `sku` | **Extensão** do 409 | `GlobalExceptionHandler` | `setProperty` na exceção |
| `correlationId` | **Extensão** da série, igual ao header `X-Correlation-Id` | `CustomizeProblemDetails` | `createResponseEntity` |
| `traceId` | **Extensão** do ASP.NET Core (id do trace distribuído) | Pronto | Não existe |

O `Content-Type` é sempre `application/problem+json`. A **RFC 9457** (2023) substituiu a **RFC 7807** (2016): o formato é o
mesmo, com esclarecimentos e um registro público de tipos.

`detail` do 404 de rota, do 405 e do 415: a RFC não obriga, e o ASP.NET Core não preenche. O Spring preenche.

## 9. SKU duplicado sem corrida

O jeito óbvio de evitar SKU repetido é perguntar antes de gravar. Só que é uma corrida: duas requisições perguntam ao
mesmo tempo, as duas ouvem "não existe" e as duas gravam. Um `MustAsync` consultando o banco tem o mesmo problema.

Aqui a fonte da verdade é o índice único `sku_unique`, criado no startup. O service grava direto, e quem perde a corrida
recebe um erro do Mongo:

```mermaid
flowchart LR
    A["InsertOneAsync / ReplaceOneAsync"] -->|"E11000 duplicate key"| B["MongoWriteException<br/>WriteError.Category = DuplicateKey"]
    B -->|"repository traduz"| C["DuplicateSkuException(sku)"]
    C -->|"GlobalExceptionHandler"| D["409 SKU already exists<br/>+ extensão sku"]
```

O `catch` fica no repository porque é ali que a infraestrutura termina: o service e o controller nunca ouvem falar de
`MongoWriteException`. No Java, o Spring Data já entrega essa exceção traduzida para `DuplicateKeyException`; aqui, conferir
a categoria é por nossa conta.

**Volume antigo?** Se a coleção já tiver SKUs repetidos (os posts #1 a #5 não tinham o índice), o Mongo se recusa a
criá-lo. O app sobe mesmo assim e registra um **WARN** com a saída: `docker compose down -v`. Qualquer outro erro na
criação do índice derruba o startup.

## 10. Pegadinhas

1. **`decimal Price` nunca falha no `[Required]`.** Sem o campo no JSON, ele vira `0` em silêncio. Por isso `decimal?` e `int?`.
2. **Corpo quebrado gera um erro a mais.** O MVC soma ao erro do JSON um `"request": ["The request field is required."]`,
   porque o parâmetro ficou nulo. A fábrica do 400 olha primeiro as chaves que só existem nesse caso (`$`, `$.price` ou vazia).
3. **Sem `UseStatusCodePages()`, o 404 de rota e o 405 saem com o corpo vazio.** Com ele, só respostas **sem corpo**
   ganham um: o 404 de domínio e o 400 passam intactos.
4. **O `When()` do FluentValidation vale para a cadeia inteira.** Em `NotEmpty().Matches(...).When(...)`, a condição desliga
   também o `NotEmpty`, e o SKU vazio passa sem erro. O conserto é `ApplyConditionTo.CurrentValidator`.
5. **`$` não é o fim do texto.** No .NET, o `$` da regex aceita uma quebra de linha no fim, e `"KB-001\n"` passaria no
   `Matches()`. Use `\z`. O `[RegularExpression]` não cai nessa: ele exige que o trecho casado cubra o texto inteiro.
6. **Dois motores ligados = mensagem em dobro.** Com o FluentValidation ativo, os atributos do DTO continuariam validando.
   O `SuppressChildValidationMetadataProvider`, do próprio MVC, desliga a validação das propriedades de um tipo sem mexer
   no `[Range]` do `limit`.
7. **Atributo em record posicional vai no parâmetro.** Com `[property: Required]` num `record`, o MVC lança
   `InvalidOperationException` na primeira requisição. Aqui o DTO é uma classe com `init`.
8. **O `Accept` do cliente pode apagar o seu erro.** O writer padrão do ProblemDetails não escreve para quem não aceita JSON;
   o handler devolve `false`, e o middleware responde no lugar dele um erro genérico, sem o title, o detail e o `sku`. Passar
   o `AdditionalMetadata` do endpoint entrega a escrita ao writer do MVC, que responde `problem+json` de qualquer jeito. O
   404 de rota e o 405, que não têm endpoint do MVC, ainda saem em `text/plain` para esse cliente.
9. **`?limit=` vazio.** Num `int`, é erro de binding. Num `int?`, vale como ausente, igual ao `defaultValue` do Spring.
10. **O `IExceptionHandler` que devolve `true` cala o log do middleware.** Se o seu handler não registrar a exceção, ninguém
    registra.
11. **Um só lugar para `instance` e `correlationId`.** O `CustomizeProblemDetails` vale para o MVC, para as status code pages e para o
    `IProblemDetailsService`. O correlation id precisa ser o primeiro middleware, senão os dois tratadores de erro não o acham.

## 11. Lado a lado com o Spring Boot

| ASP.NET Core 10 | FluentValidation | Spring Boot 4.2 |
|---|---|---|
| `[ApiController]` (valida sozinho) | `FluentValidationActionFilter` (à mão) | `@Valid` no parâmetro |
| `[Required]` / `[MaxLength]` / `[RegularExpression]` | `NotEmpty` / `MaximumLength` / `Matches` | `@NotBlank` / `@Size` / `@Pattern` |
| `[Range(MinimumIsExclusive = true)]` / `[Range]` | `GreaterThan` / `InclusiveBetween` | `@DecimalMin(inclusive = false)` / `@Min` + `@Max` |
| `[DecimalDigits]` (à mão) | `PrecisionScale` | `@Digits` |
| `ModelState` / `ModelError` | `ValidationResult` / `ValidationFailure` | `BindingResult` / `FieldError` |
| `ModelStateInvalidFilter` + `InvalidModelStateResponseFactory` | a mesma fábrica | `MethodArgumentNotValidException` (corpo) |
| o mesmo `ModelState` | não valida parâmetro primitivo | `HandlerMethodValidationException` (parâmetros) |
| `IExceptionHandler` + `UseExceptionHandler` | | `@RestControllerAdvice` + `@ExceptionHandler` |
| `AddProblemDetails` + `UseStatusCodePages` + client error mapping | | `ResponseEntityExceptionHandler` |
| à mão (`StatusCodeSelector` só escolhe o status) | | `ErrorResponseException` |
| `ProblemDetails` / `ValidationProblemDetails` | | `ProblemDetail` |
| `AddProblemDetails()` | | `spring.mvc.problemdetails.enabled=true` |
| `IStringLocalizer` + `AddDataAnnotationsLocalization` | `LanguageManager` | `MessageSource` (`problemDetail.title.*`, `ValidationMessages.properties`) |
| `ValidateDataAnnotations().ValidateOnStart()` | | `@ConfigurationProperties` + `@Validated` |
| `MongoWriteException` + `ServerErrorCategory.DuplicateKey` | | `DuplicateKeyException` (traduzida pelo Spring Data) |
| Authorization filter | | `HandlerInterceptor` |

### Pronto x à mão, nos dois sentidos

| Recurso | ASP.NET Core | Spring Boot |
|---|---|---|
| 400 com a lista de campos (`errors`) | **Pronto** no `[ApiController]`; a fábrica daqui só ajusta detalhes | À mão: dois overrides no `ApiExceptionHandler` |
| Exceção que carrega o próprio ProblemDetails | À mão: um `switch` no `GlobalExceptionHandler` | **Pronto:** `extends ErrorResponseException` |
| Validação automática do FluentValidation | À mão: `FluentValidationActionFilter` | Não se aplica: o Bean Validation já entra sozinho |
| Limite de dígitos, sem contar zeros à direita | À mão nos atributos, **pronto** no FluentValidation | A anotação `@Digits` vem **pronta**; ignorar os zeros à direita num `BigDecimal` pede um validador próprio |
| Validação da configuração no startup | **Pronto** | **Pronto** |

## 12. O que o .NET não tem pronto (e tudo bem)

**Uma exceção que já sabe virar resposta.** No Spring, a classe da exceção diz tudo e nenhum handler é necessário:

```java
public class DuplicateSkuException extends ErrorResponseException { /* status, title, detail, sku */ }
```

Aqui a tradução fica num `switch`, longe da exceção:

```csharp
DuplicateSkuException duplicate => new ProblemDetails
{
    Status = StatusCodes.Status409Conflict,
    Title = "SKU already exists",
    Detail = duplicate.Message,
    Extensions = { ["sku"] = duplicate.Sku },
},
```

O mais perto de pronto é o `StatusCodeSelector` (.NET 9+), que escolhe só o **status**; title específico, detail e
extensões continuam à mão:

```csharp
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = ex => ex is ProductNotFoundException ? 404 : 500,
});
```

Tem um lado bom: o domínio não conhece HTTP, e a lista completa de "o que vira o quê" cabe numa tela.

**A ligação do FluentValidation com o MVC**, desde que o pacote oficial foi depreciado. São poucas linhas, e elas deixam
explícito em que momento o validator roda.

**O par do `@Digits`.** O [`DecimalDigitsAttribute`](src/Lkd.ValidacaoErros.Api/Validation/DecimalDigitsAttribute.cs) resolve
em duas comparações.

No outro sentido, o repo Java tem a seção **"O que o Spring não tem pronto (e tudo bem)"**: lá, quem se escreve à mão é o
`errors` por campo. ([lkd-validacao-erros-6-java](https://github.com/LeaoSomogyi/lkd-validacao-erros-6-java))

## 13. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes sobem a API **inteira** com `WebApplicationFactory<Program>` e um repository em memória que imita o índice único.
Nenhum Mongo é necessário. Os casos de validação são `[Theory]` sobre os **dois motores**, com o mesmo corpo e a mesma
resposta esperada.

| Arquivo | O que cobre |
|---|---|
| `ValidationTests` | Os casos de referência da série, bordas em que os motores poderiam divergir, `limit`, `Invalid JSON` |
| `ErrorTests` | 401 antes de 400 e de 415, 405 com `Allow`, 404 de rota, 500 sem vazar a mensagem, correlation id em cada caminho |
| `ProductsTests` | CRUD, 404, 409 no POST e no PUT, PUT que mantém o próprio SKU |
| `ProductRequestValidatorTests` | `PrecisionScale` e `[DecimalDigits]` decidindo igual, sem HTTP |
| `GlobalExceptionHandlerTests` | Cada exceção no status certo |
| `MongoErrorsTests` | O classificador "é duplicidade?" e a definição do índice |
| `StartupTests` | Chave em branco e motor desconhecido: o app não sobe |
| `OpenApiTests` | As regras no schema (nos dois motores) e os erros documentados em cada operação |

> O CI roda `dotnet test`, sobe o compose e executa o smoke **duas vezes**, uma por motor, na mesma imagem.

## 14. Performance (k6)

A pergunta aqui é: **quanto custa errar?** O [`perf/load.js`](perf/load.js), idêntico nos dois repos, faz cinco chamadas por
iteração, com 50 VUs por 30 segundos:

| Chamada | O que mede |
|---|---|
| `get-ok` | A linha de base: um GET que dá certo |
| `invalid` | Validação + ProblemDetails com quatro campos |
| `not-found` | Ida ao Mongo + exceção de domínio até o handler |
| `duplicate` | Ida ao Mongo + índice único + tradução da exceção |
| `malformed` | JSON quebrado, recusado antes do controller |

As respostas 4xx são esperadas e não contam como falha. Uma rodada por motor:

```bash
mkdir -p perf/results
docker compose up --build -d --wait mongo app
docker compose --profile perf run --rm k6

export VALIDATION_ENGINE=FluentValidation   # export: o "run" do k6 também lê o compose e não pode recriar o app com o padrão
docker compose up -d --wait --force-recreate app
docker compose --profile perf run --rm k6
unset VALIDATION_ENGINE
```

Os arquivos saem em `perf/results/summary-aspnetcore-10-<motor>.json`. Não é um benchmark definitivo: rode mais de uma vez e
descarte a primeira, que inclui o aquecimento. `cpus: "2"` e `mem_limit: 1g` são iguais nos dois repos.

### Resultados

**ASP.NET Core 10 + DataAnnotations**

| Rodada | req/s | p95 `get-ok` | p95 `invalid` | p95 `not-found` | p95 `duplicate` | p95 `malformed` |
|---|---|---|---|---|---|---|
| Fria (mediana usada no artigo) | 23.833 | 4,6 ms | 3,1 ms | 4,7 ms | 4,8 ms | 3,2 ms |
| Quente | 24.076 | 3,4 ms | 2,5 ms | 3,5 ms | 3,8 ms | 2,5 ms |

**ASP.NET Core 10 + FluentValidation**

| Rodada | req/s | p95 `get-ok` | p95 `invalid` | p95 `not-found` | p95 `duplicate` | p95 `malformed` |
|---|---|---|---|---|---|---|
| Fria (mediana usada no artigo) | 22.327 | 5,1 ms | 3,5 ms | 5,2 ms | 5,5 ms | 3,5 ms |
| Quente | 21.853 | 3,7 ms | 2,7 ms | 3,8 ms | 4,0 ms | 2,8 ms |

Medianas das rodadas 2 a 5 (5 rodadas, `down -v` entre elas; a quente é a segunda carga no mesmo container), 21/12/2026, Apple M5, Docker 29.9.3, k6 v2.4.0, 2 CPUs e 1 GB por app, .NET 10.0.16.

## 15. Estrutura de pastas

```text
lkd-validacao-erros-6-net/
├── Lkd.ValidacaoErros.sln
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # CPM: as versões dos pacotes, num lugar só
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app (VALIDATION_ENGINE) + k6 no profile "perf"
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java)
│   └── results/                   # summary-<stack>-<motor>.json (gerado)
├── scripts/
│   └── smoke.sh                   # smoke test do contrato (idêntico ao do repo Java)
├── src/
│   └── Lkd.ValidacaoErros.Api/
│       ├── Program.cs             # registro dos serviços e a ordem do pipeline
│       ├── Configuration/         # AppOptions (validadas no startup), JSON, Mongo, OpenAPI
│       ├── Controllers/           # Products, Validation (motor ativo), Errors (boom), Health
│       ├── Domain/                # Product e as duas exceções de domínio
│       ├── Dtos/                  # ProductRequest (as regras em atributos), respostas, mapeamento
│       ├── Repositories/          # Mongo, índice único, tradução do erro de chave duplicada
│       ├── Services/              # ProductService
│       ├── Validation/            # DecimalDigits, ProductRequestValidator, filtro e escolha do motor
│       └── Web/                   # formato do 400, exceções, API key, correlation id
└── tests/
    └── Lkd.ValidacaoErros.Tests/
        ├── Infrastructure/        # ApiFactory, FluentApiFactory, repository em memória, casos de referência
        └── *Tests.cs              # ver "Testes"
```

## 16. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
