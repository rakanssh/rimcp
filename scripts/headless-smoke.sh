#!/usr/bin/env bash
# Boots RimWorld headless in a container with a copy of the RimMCP build, its own save-data folder
# and settings (never the player's), reaches a map with the game's -quicktest, and runs
# scripts/headless_smoke.py against the bridge on a port of its own.
#
#   RIMWORLD_DIR=~/.local/share/Steam/steamapps/common/RimWorld scripts/headless-smoke.sh
#
# The game folder is mounted read-only and a copy of RiMCP/ (built first) is mounted over its Mods
# folder, so neither the game's Mods folder nor the player's config or saves are touched. The
# container is capped at 2 CPUs and 4 GB and stopped when the test ends. Runs are kept under
# ${XDG_CACHE_HOME:-~/.cache}/rimcp/headless/ (the last few) for their logs.
#   Env: RIMCP_SMOKE_PORT (39599), RIMCP_SMOKE_DLCS=1 to load the DLCs, RIMCP_SMOKE_TIMEOUT (600 s).
#   Cleanup: docker image rm rimcp-gamehost:1; rm -rf ~/.cache/rimcp/headless
# Set DOCKER="sudo docker" when your user cannot reach the Docker daemon.
set -euo pipefail

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
rimworld="${RIMWORLD_DIR:?Set RIMWORLD_DIR to the RimWorld install folder}"
read -r -a docker <<< "${DOCKER:-docker}"
port="${RIMCP_SMOKE_PORT:-39599}"
limit="${RIMCP_SMOKE_TIMEOUT:-600}"
image="rimcp-gamehost:1"
name="rimcp-headless-smoke"

if [ ! -f "$repo/RiMCP/Assemblies/RiMCP.dll" ]; then
  echo "Build the mod first: RiMCP/Assemblies/RiMCP.dll is missing." >&2
  exit 2
fi
# The test-only fixture mod (tests/HeadlessFixture) places what the smoke cases need on the map.
if [ ! -f "$repo/tests/HeadlessFixture/Assemblies/RiMCPHeadlessFixture.dll" ]; then
  echo "Build the fixture first: scripts/dotnet-docker.sh dotnet build tests/HeadlessFixture/Source/HeadlessFixture.csproj -c Release -p:RimWorldManagedPath=/rimworld" >&2
  exit 2
fi
if ! "${docker[@]}" image inspect "$image" > /dev/null 2>&1; then
  "${docker[@]}" build --cpu-quota 200000 --memory 2g -t "$image" - <<'EOF'
FROM ubuntu:24.04@sha256:b70dd3c4c01054b2d52f59986b17a9b070612a0a8eee1bc8a8dde885bd120e18
RUN apt-get update && apt-get install -y --no-install-recommends libicu74 libssl3 ca-certificates curl python3 && rm -rf /var/lib/apt/lists/*
EOF
fi

cache="${XDG_CACHE_HOME:-$HOME/.cache}/rimcp/headless"
run="$cache/$(date +%Y%m%d-%H%M%S)"
mkdir -p "$run/data/Config" "$run/mods" "$run/home"
ls -1dt "$cache"/*/ 2>/dev/null | tail -n +6 | xargs -r rm -rf
cp -r "$repo/RiMCP" "$run/mods/RiMCP"
rm -rf "$run/mods/RiMCP/Source"
mkdir -p "$run/mods/RiMCPHeadlessFixture"
cp -r "$repo/tests/HeadlessFixture/About" "$repo/tests/HeadlessFixture/Assemblies" "$run/mods/RiMCPHeadlessFixture/"

mods="    <li>ludeon.rimworld</li>"
if [ "${RIMCP_SMOKE_DLCS:-0}" = 1 ]; then
  for dlc in royalty ideology biotech anomaly odyssey; do
    mods="$mods
    <li>ludeon.rimworld.$dlc</li>"
  done
fi
version="$(head -n1 "$rimworld/Version.txt" | tr -d '\r')"
cat > "$run/data/Config/ModsConfig.xml" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<ModsConfigData>
  <version>$version</version>
  <activeMods>
$mods
    <li>rakanssh.rimcp</li>
    <li>rakanssh.rimcp.headlessfixture</li>
  </activeMods>
  <knownExpansions>
    <li>ludeon.rimworld.royalty</li>
    <li>ludeon.rimworld.ideology</li>
    <li>ludeon.rimworld.biotech</li>
    <li>ludeon.rimworld.anomaly</li>
    <li>ludeon.rimworld.odyssey</li>
  </knownExpansions>
</ModsConfigData>
EOF
token="$(head -c 24 /dev/urandom | base64 | tr -dc 'A-Za-z0-9')"
umask 077
cat > "$run/data/Config/Mod_RiMCP_RiMCPMod.xml" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<SettingsBlock>
	<ModSettings Class="RiMCP.Settings.RiMCPSettings">
		<accessPreset>full</accessPreset>
		<port>$port</port>
		<token>$token</token>
		<unattendedSetup>True</unattendedSetup>
	</ModSettings>
</SettingsBlock>
EOF
umask 022

stop() {
  "${docker[@]}" stop -t 5 "$name" > /dev/null 2>&1 || true
}
trap stop EXIT
"${docker[@]}" rm -f "$name" > /dev/null 2>&1 || true
"${docker[@]}" run -d --rm --name "$name" --cpus 2 --memory 4g --network host \
  --user "$(id -u):$(id -g)" -e HOME=/home/run -e XDG_CONFIG_HOME=/home/run/.config -e XDG_DATA_HOME=/home/run/.local/share \
  -v "$rimworld:/rimworld:ro" -v "$run/mods:/rimworld/Mods:ro" -v "$run/data:/data" -v "$run/home:/home/run" \
  -w /rimworld "$image" \
  sh -c "timeout $limit ./RimWorld -Headless -NoCrashDialog -SuppressUnityStubs -quicktest -savedatafolder=/data > /data/stdout.log 2>&1" > /dev/null

echo "Run folder: $run"
RIMCP_SMOKE_URL="http://127.0.0.1:$port" RIMCP_SMOKE_TOKEN="$token" RIMCP_SMOKE_EVENTS="$run/data/RiMCP/watch-events.jsonl" \
  timeout "$limit" python3 -I "$repo/scripts/headless_smoke.py"
