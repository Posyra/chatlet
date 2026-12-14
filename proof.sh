#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")"
if ! command -v dotnet >/dev/null 2>&1 && [ -x "$HOME/.dotnet/dotnet" ]; then
    export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
for option in "$@"; do
    case "$option" in
        --companions|--examples|--walkthrough) python3 -m build.companions; break ;;
    esac
done
for option in "$@"; do
    if [ "$option" = --walkthrough ] || [ "$option" = --companions ] || [ "$option" = --examples ] || [ "$option" = --integration ] || [ "$option" = --bundle ]; then
        ./build.sh Release -t:EverywherePack -warnaserror
        break
    fi
done
if [ "$#" = 1 ] && [ "$1" = --examples ]; then
    dotnet run --project tests/Chatlet.Proof/Chatlet.Proof.csproj -c Debug -p:TreatWarningsAsErrors=true -- "$PWD/proof-out" --examples --english
fi
exec dotnet run --project tests/Chatlet.Proof/Chatlet.Proof.csproj -c Debug -p:TreatWarningsAsErrors=true -- "$PWD/proof-out" "$@"
