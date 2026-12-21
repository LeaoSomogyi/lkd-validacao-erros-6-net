#!/usr/bin/env bash
# Smoke test do contrato HTTP — IDÊNTICO nos repos -java e -net.
# Uso: BASE_URL=http://localhost:8081 ./scripts/smoke.sh
# Opcional: EXPECTED_ENGINE=bean-validation | data-annotations | fluent-validation
set -euo pipefail
BASE_URL="${BASE_URL:-http://localhost:8080}"
API_KEY="${API_KEY:-lkd-demo-key}"
RUN="${RUN:-$(date +%s)}"   # SKUs únicos por execução (o índice sku_unique recusa repetidos)
fail() { echo "❌ $1"; exit 1; }
ok()   { echo "✅ $1"; }

echo "Aguardando $BASE_URL/health ..."
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/health" >/dev/null 2>&1; then break; fi
  sleep 2
  [ "$i" = 60 ] && fail "app não respondeu /health em 120s"
done
ok "/health ($(curl -fsS "$BASE_URL/health" | jq -r .stack))"

hdr=$(mktemp); body=$(mktemp)
ct='Content-Type: application/json'
get() { curl -s -o "$body" -D "$hdr" -w '%{http_code}' "$BASE_URL$1"; }
send() { # send <método> <rota> <corpo>  (com a chave)
  curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X "$1" -H "$ct" -H "X-Api-Key: $API_KEY" --data-binary "$3" "$BASE_URL$2"
}
problem() { # problem <status> <title>: o ProblemDetails padrão da série
  grep -qi '^content-type: application/problem+json' "$hdr" || fail "Content-Type não é problem+json ($1): $(grep -i '^content-type' "$hdr" || true)"
  jq -e --argjson s "$1" --arg t "$2" '.status == $s and .title == $t
    and (.type | startswith("https://tools.ietf.org/html/rfc9110#section-"))
    and (.instance | startswith("/")) and (.correlationId | length > 0)' "$body" >/dev/null \
    || fail "ProblemDetails inesperado (esperado $1 \"$2\"): $(cat "$body")"
}
errors() { # errors <json esperado>: compara o campo errors como conjunto
  jq -e --argjson e "$1" '(.errors | with_entries(.value |= sort)) == ($e | with_entries(.value |= sort))' "$body" >/dev/null \
    || fail "errors inesperado. Esperado: $1. Veio: $(jq -c .errors "$body")"
}
invalid() { # invalid <corpo> <errors esperado>
  code=$(send POST /api/products "$1")
  [ "$code" = 400 ] || fail "POST $1 devolveu $code (esperado 400): $(cat "$body")"
  problem 400 "One or more validation errors occurred."
  jq -e '.detail == "See the '"'"'errors'"'"' field for details."' "$body" >/dev/null || fail "detail do 400 inesperado: $(cat "$body")"
  errors "$2"
}

# --- Motor de validação ------------------------------------------------------------------
code=$(get /api/validation)
[ "$code" = 200 ] || fail "/api/validation devolveu $code"
engine=$(jq -r .engine "$body")
if [ -n "${EXPECTED_ENGINE:-}" ]; then
  [ "$engine" = "$EXPECTED_ENGINE" ] || fail "motor $engine, esperado $EXPECTED_ENGINE"
fi
ok "motor de validação: $engine"

# --- Peça 7: 401 antes de 400 (nos dois) ----------------------------------------------------
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H "$ct" --data-binary '{"name":""}' "$BASE_URL/api/products")
[ "$code" = 401 ] || fail "POST sem chave e corpo inválido devolveu $code (esperado 401)"
problem 401 "Unauthorized"
ok "sem chave + corpo inválido -> 401"

# --- Peças 1 a 3: validação (mesmas regras, mesmas mensagens) --------------------------------
REQ='["name is required"]'
invalid '{"name":"","sku":"","price":0,"stock":-1}' \
  '{"name":["name is required"],"sku":["sku is required"],"price":["price must be greater than 0"],"stock":["stock must be between 0 and 100000"]}'
ok "caso 1 (vazios e negativos)"
invalid '{}' '{"name":["name is required"],"sku":["sku is required"],"price":["price is required"],"stock":["stock is required"]}'
ok "caso 2 (corpo vazio {})"
long=$(printf 'a%.0s' $(seq 1 101))
invalid "{\"name\":\"$long\",\"sku\":\"kb 1\",\"price\":1234567.891,\"stock\":100001}" \
  '{"name":["name must have at most 100 characters"],"sku":["sku must be 3 to 20 characters: A-Z, 0-9 or '"'"'-'"'"'"],"price":["price must have at most 6 integer digits and 2 decimals"],"stock":["stock must be between 0 and 100000"]}'
ok "caso 3 (tamanho, formato, dígitos, faixa)"
invalid '{"name":"   ","sku":"   ","price":-1,"stock":0}' \
  "{\"name\":$REQ,\"sku\":[\"sku is required\",\"sku must be 3 to 20 characters: A-Z, 0-9 or '-'\"],\"price\":[\"price must be greater than 0\"]}"
ok "caso 4 (só espaços: sku com duas mensagens, sem duplicar)"
invalid '{"name":"Teclado","sku":"KB-001","price":0.001,"stock":0}' '{"price":["price must have at most 6 integer digits and 2 decimals"]}'
ok "caso 5 (três casas decimais)"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -H 'X-Correlation-Id: smoke-123' "$BASE_URL/api/products?limit=0")
[ "$code" = 400 ] || fail "limit=0 devolveu $code (esperado 400)"
problem 400 "One or more validation errors occurred."
errors '{"limit":["limit must be between 1 and 100"]}'
grep -qi '^x-correlation-id: smoke-123' "$hdr" || fail "correlation id não voltou no header"
jq -e '.correlationId == "smoke-123"' "$body" >/dev/null || fail "correlationId do corpo difere do header: $(cat "$body")"
code=$(get "/api/products?limit=101")
[ "$code" = 400 ] || fail "limit=101 devolveu $code (esperado 400)"
errors '{"limit":["limit must be between 1 and 100"]}'
ok "limit fora da faixa -> 400 com errors.limit (correlation id no header e no corpo)"

# --- Peça 5: erros do framework ------------------------------------------------------------------
for bad in '{"name":' '{"name":"Teclado","sku":"KB-001","price":"abc","stock":1}' ''; do
  code=$(send POST /api/products "$bad")
  [ "$code" = 400 ] || fail "POST com corpo '$bad' devolveu $code (esperado 400)"
  problem 400 "Invalid JSON"
  jq -e '.errors == null' "$body" >/dev/null || fail "Invalid JSON não deveria ter errors: $(cat "$body")"
done
ok "JSON quebrado, tipo errado e corpo vazio -> 400 Invalid JSON"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X POST -H 'Content-Type: text/plain' -H "X-Api-Key: $API_KEY" --data-binary 'oi' "$BASE_URL/api/products")
[ "$code" = 415 ] || fail "POST text/plain devolveu $code (esperado 415)"
problem 415 "Unsupported Media Type"
ok "text/plain -> 415"

code=$(get /api/nada)
[ "$code" = 404 ] || fail "rota inexistente devolveu $code"
problem 404 "Not Found"
ok "rota inexistente -> 404 ProblemDetails"

code=$(get /api/errors/boom)
[ "$code" = 500 ] || fail "boom devolveu $code"
problem 500 "Internal Server Error"
jq -e '.detail == "An unexpected error occurred."' "$body" >/dev/null || fail "detail do 500 inesperado: $(cat "$body")"
if grep -q 'falha proposital' "$body"; then fail "mensagem da exceção vazou no 500"; fi
ok "exceção não tratada -> 500 sem vazar a mensagem"

# --- CRUD + peça 4: 404 e 409 sem try/catch no controller --------------------------------------
sku_a="SMOKE-$RUN"; sku_b="SMOKEB-$RUN"
code=$(send POST /api/products "{\"name\":\"Teclado\",\"sku\":\"$sku_a\",\"price\":199.90,\"stock\":10}")
[ "$code" = 201 ] || fail "POST válido devolveu $code: $(cat "$body")"
grep -qi '^location:' "$hdr" || fail "201 sem header Location"
id_a=$(jq -r .id "$body")
grep -q '"price":199.90' "$body" || fail "escala do decimal perdida (esperado 199.90): $(cat "$body")"
ok "POST -> 201 (id $id_a)"

code=$(send POST /api/products "{\"name\":\"Mouse\",\"sku\":\"$sku_b\",\"price\":10.500,\"stock\":0}")
[ "$code" = 201 ] || fail "POST com zero à direita (caso 6) devolveu $code: $(cat "$body")"
id_b=$(jq -r .id "$body")
ok "caso 6 (10.500 passa: zeros à direita não contam)"

code=$(send POST /api/products "{\"name\":\"Outro\",\"sku\":\"$sku_a\",\"price\":5,\"stock\":1}")
[ "$code" = 409 ] || fail "SKU duplicado devolveu $code (esperado 409): $(cat "$body")"
problem 409 "SKU already exists"
jq -e --arg s "$sku_a" '.sku == $s and .detail == "A product with SKU '"'"'\($s)'"'"' already exists."' "$body" >/dev/null || fail "409 inesperado: $(cat "$body")"
ok "SKU duplicado -> 409 com a extensão sku"

code=$(send PUT "/api/products/$id_b" "{\"name\":\"Mouse\",\"sku\":\"$sku_a\",\"price\":10.50,\"stock\":0}")
[ "$code" = 409 ] || fail "PUT para SKU de outro produto devolveu $code (esperado 409)"
problem 409 "SKU already exists"
code=$(send PUT "/api/products/$id_a" "{\"name\":\"Teclado 2\",\"sku\":\"$sku_a\",\"price\":149.90,\"stock\":5}")
[ "$code" = 200 ] || fail "PUT mantendo o próprio SKU devolveu $code: $(cat "$body")"
jq -e '.name == "Teclado 2" and .stock == 5' "$body" >/dev/null || fail "PUT inesperado: $(cat "$body")"
invalid_put=$(send PUT "/api/products/$id_a" '{"name":"Teclado","sku":"x","price":1,"stock":1}')
[ "$invalid_put" = 400 ] || fail "PUT inválido devolveu $invalid_put (esperado 400)"
errors "{\"sku\":[\"sku must be 3 to 20 characters: A-Z, 0-9 or '-'\"]}"
ok "PUT -> 409 no SKU de outro, 200 no próprio, 400 inválido"

code=$(get "/api/products/$id_a")
[ "$code" = 200 ] || fail "GET por id devolveu $code"
jq -e '.name == "Teclado 2" and (.createdAt | endswith("Z"))' "$body" >/dev/null || fail "GET com formato inesperado: $(cat "$body")"
code=$(get "/api/products?limit=2")
[ "$code" = 200 ] || fail "lista devolveu $code"
jq -e 'type == "array" and length >= 1 and length <= 2' "$body" >/dev/null || fail "lista inesperada: $(head -c 300 "$body")"
ok "GET por id e lista com limit"

code=$(get "/api/products/000000000000000000000000")
[ "$code" = 404 ] || fail "GET inexistente devolveu $code"
problem 404 "Product not found"
jq -e '.detail == "Product '"'"'000000000000000000000000'"'"' was not found."' "$body" >/dev/null || fail "404 inesperado: $(cat "$body")"
code=$(get "/api/products/nao-e-objectid")
[ "$code" = 404 ] || fail "id inválido devolveu $code (esperado 404)"
problem 404 "Product not found"
ok "GET inexistente e id inválido -> 404"

code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X PATCH -H "$ct" -H "X-Api-Key: $API_KEY" --data-binary '{}' "$BASE_URL/api/products/$id_a")
[ "$code" = 405 ] || fail "PATCH devolveu $code (esperado 405)"
problem 405 "Method Not Allowed"
grep -qi '^allow:.*GET' "$hdr" || fail "405 sem header Allow com GET"
ok "PATCH -> 405 ProblemDetails com Allow"

for id in "$id_a" "$id_b"; do
  code=$(curl -s -o /dev/null -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id")
  [ "$code" = 204 ] || fail "DELETE devolveu $code"
done
code=$(curl -s -o "$body" -D "$hdr" -w '%{http_code}' -X DELETE -H "X-Api-Key: $API_KEY" "$BASE_URL/api/products/$id_a")
[ "$code" = 404 ] || fail "DELETE repetido devolveu $code (esperado 404)"
problem 404 "Product not found"
ok "DELETE -> 204, repetido -> 404"

# Deixa um produto gravado para o CI mostrar o documento real no Mongo
code=$(send POST /api/products "{\"name\":\"Teclado mecânico\",\"sku\":\"KEEP-$RUN\",\"price\":199.90,\"stock\":10}")
[ "$code" = 201 ] || fail "POST do produto mantido devolveu $code: $(cat "$body")"
ok "produto KEEP-$RUN mantido para inspeção"

# --- Swagger ----------------------------------------------------------------------------------
code=$(get "/openapi/v1.json")
[ "$code" = 200 ] || fail "openapi devolveu $code"
jq -e '.paths["/api/products"] and .paths["/api/products/{id}"] and .paths["/api/validation"] and .components.securitySchemes.ApiKey' "$body" >/dev/null || fail "openapi sem as rotas ou sem esquema ApiKey"
jq -e '.components.schemas.ProductRequest.properties.name.maxLength == 100 and (.components.schemas.ProductRequest.properties.sku.pattern | length > 0)' "$body" >/dev/null \
  || fail "as regras de validação não chegaram ao schema ProductRequest: $(jq -c '.components.schemas.ProductRequest' "$body")"
ok "openapi (com maxLength e pattern vindos das anotações)"

code=$(curl -s -L -o /dev/null -w '%{http_code}' "$BASE_URL/swagger")
[ "$code" = 200 ] || fail "swagger ui devolveu $code"
ok "swagger ui"

echo "🎉 smoke test OK em $BASE_URL ($engine)"
