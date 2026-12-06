#!/usr/bin/env bash
# Confere o pacote como um usuário o recebe: empacota, cria um projeto novo que instala `Pinga` do
# .nupkg local (o equivalente a `dotnet add package Pinga`) e compila todos os blocos de primeiro envio do
# README. Com PINGA_API_KEY e PINGA_BASE_URL definidos, também executa o envio.
#
#   scripts/verify-package.sh
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/src/Pinga/Pinga.csproj")"
dotnet pack "$root/src/Pinga/Pinga.csproj" -c Release -o "$work/feed" --nologo -v quiet

mkdir -p "$work/app"
cat > "$work/app/app.csproj" <<CSPROJ
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <RestoreAdditionalProjectSources>$work/feed</RestoreAdditionalProjectSources>
  </PropertyGroup>
</Project>
CSPROJ
(cd "$work/app" && dotnet add package Pinga --version "$version" --source "$work/feed" >/dev/null)

# Todos os blocos ```csharp marcados com <!-- primeiro-envio --> no README, sem alteração, na ordem
# (programa único: os blocos seguintes reaproveitam o que os anteriores declaram). blocks.map guarda
# "linha-em-Program.cs linha-em-README.md" do início de cada bloco, para apontar o bloco que falhar.
awk -v map="$work/blocks.map" '
  /<!-- primeiro-envio -->/ { flag = 1; next }
  flag && /^```csharp/ { inblock = 1; flag = 0; print out + 1, NR + 1 >> map; next }
  inblock && /^```/ { inblock = 0; next }
  inblock { print; out++ }
' "$root/README.md" > "$work/app/Program.cs"
if [ ! -s "$work/app/Program.cs" ]; then
  echo "Exemplo de primeiro envio não encontrado no README" >&2
  exit 1
fi
blocks="$(wc -l < "$work/blocks.map")"

if ! dotnet build "$work/app" -c Release --nologo -v quiet >"$work/build.log" 2>&1; then
  cat "$work/build.log" >&2
  # Program.cs(LINHA,col): error ... -> bloco do README que contém a linha
  grep -o 'Program\.cs([0-9]*' "$work/build.log" | grep -o '[0-9]*$' | sort -un | while read -r l; do
    awk -v l="$l" '{ if ($1 <= l) { n = NR; start = $1; rd = $2 } } END { printf "Bloco %d do README falhou em README.md:%d\n", n, rd + l - start }' "$work/blocks.map" >&2
  done
  exit 1
fi
echo "Pacote Pinga $version instala e os $blocks blocos do README compilam."

if [ -n "${PINGA_API_KEY:-}" ] && [ -n "${PINGA_BASE_URL:-}" ]; then
  dotnet run --project "$work/app" -c Release --no-build
fi
