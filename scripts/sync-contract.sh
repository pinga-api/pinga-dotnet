#!/usr/bin/env bash
# Atualiza a cópia vendorizada do contrato público (openapi/openapi-public.json), byte a byte.
#
# Fonte padrão: https://docs.pinga.api.br/openapi-public.json. Para testar contra um contrato ainda
# não publicado, passe um caminho local ou outra URL: scripts/sync-contract.sh <fonte>
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
source="${1:-https://docs.pinga.api.br/openapi-public.json}"
tmp="$(mktemp)"
trap 'rm -f "$tmp"' EXIT
if [[ "$source" =~ ^https?:// ]]; then
  curl -fsSL "$source" -o "$tmp"
else
  cp "$source" "$tmp"
fi
python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); assert d.get("openapi") and d.get("paths"), "não parece um documento OpenAPI"' "$tmp"
cp "$tmp" "$root/openapi/openapi-public.json"
echo "openapi/openapi-public.json atualizado a partir de $source"
