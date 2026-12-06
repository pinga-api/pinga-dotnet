#!/usr/bin/env bash
# Confere o pacote como um usuário o recebe: empacota, cria um projeto novo que instala `Pinga` do
# .nupkg local (o equivalente a `dotnet add package Pinga`) e compila o exemplo de primeiro envio do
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

# O primeiro bloco ```csharp marcado com <!-- primeiro-envio --> no README, sem alteração.
awk '/<!-- primeiro-envio -->/{flag=1; next} flag && /^```csharp/{inblock=1; next} inblock && /^```/{exit} inblock{print}' "$root/README.md" > "$work/app/Program.cs"
if [ ! -s "$work/app/Program.cs" ]; then
  echo "Exemplo de primeiro envio não encontrado no README" >&2
  exit 1
fi

dotnet build "$work/app" -c Release --nologo -v quiet
echo "Pacote Pinga $version instala e o exemplo do README compila."

if [ -n "${PINGA_API_KEY:-}" ] && [ -n "${PINGA_BASE_URL:-}" ]; then
  dotnet run --project "$work/app" -c Release --no-build
fi
