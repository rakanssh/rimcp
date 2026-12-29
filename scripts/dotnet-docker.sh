#!/usr/bin/env bash
# Runs a command in the .NET 10 SDK container, for building and testing without a local .NET SDK.
# The repository is mounted at /src and the RimWorld 1.7 install, read-only, at /rimworld, so
# build references are passed as RimWorldManagedPath=/rimworld. NuGet packages are cached in the
# repository's ignored .nuget/ folder, and files are written as the calling user.
#
#   RIMWORLD_DIR=~/.local/share/Steam/steamapps/common/RimWorld \
#     scripts/dotnet-docker.sh dotnet build RiMCP/Source/RiMCP.csproj -c Release -p:RimWorldManagedPath=/rimworld
#
# Set DOCKER="sudo docker" when your user cannot reach the Docker daemon, and RIMCP_DOTNET_IMAGE to
# use another image.
set -euo pipefail

image="${RIMCP_DOTNET_IMAGE:-mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd}"
rimworld="${RIMWORLD_DIR:?Set RIMWORLD_DIR to the RimWorld 1.7 install folder, the one holding Assembly-CSharp.dll}"
repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
read -r -a docker <<< "${DOCKER:-docker}"

if [ ! -f "$rimworld/Assembly-CSharp.dll" ]; then
  echo "No Assembly-CSharp.dll in $rimworld" >&2
  exit 2
fi
if [ "$#" -eq 0 ]; then
  set -- dotnet --info
fi

tty=()
if [ -t 0 ] && [ -t 1 ]; then
  tty=(-it)
fi

exec "${docker[@]}" run --rm "${tty[@]}" \
  --user "$(id -u):$(id -g)" \
  -e HOME=/tmp \
  -e DOTNET_CLI_HOME=/tmp \
  -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
  -e DOTNET_NOLOGO=1 \
  -e NUGET_PACKAGES=/src/.nuget/packages \
  -v "$repo:/src" \
  -v "$rimworld:/rimworld:ro" \
  -w /src \
  "$image" "$@"
