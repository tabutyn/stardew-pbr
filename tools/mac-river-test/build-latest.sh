#!/bin/bash
set -euo pipefail
export PATH="/usr/bin:/bin:/usr/sbin:/sbin:/opt/homebrew/bin:/usr/local/bin"
export GIT_TERMINAL_PROMPT=0
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
repository=https://github.com/tabutyn/stardew-pbr.git
test_directory=$1
dotnet=$2
runtime="$test_directory/Game/MacOS"
build="$test_directory/Build"
source="$build/Source"
mod="$runtime/Mods/StardewPBR"

if [ ! -x "$dotnet" ] || [ ! -f "$runtime/StardewModdingAPI.dll" ] || [ ! -d "$mod" ]; then
    echo "River Test needs its .NET SDK, SMAPI and the installed mod." >&2
    exit 1
fi

mkdir -p "$build"
export DOTNET_ROOT="$(dirname "$dotnet")"
export DOTNET_CLI_HOME="$build/dotnet-home"
export NUGET_PACKAGES="$build/packages"

if [ ! -d "$source/.git" ]; then
    clone="$(mktemp -d "$build/clone.XXXXXXXX")"
    trap 'rm -rf "$clone"' EXIT
    /usr/bin/git clone --single-branch --branch main "$repository" "$clone/Source"
    mv "$clone/Source" "$source"
    rmdir "$clone"
    trap - EXIT
fi
if [ "$(/usr/bin/git -C "$source" remote get-url origin)" != "$repository" ] ||
   [ "$(/usr/bin/git -C "$source" branch --show-current)" != main ] ||
   [ -n "$(/usr/bin/git -C "$source" status --porcelain --untracked-files=no)" ]; then
    echo "River Test stopped because its separate build checkout was modified: $source" >&2
    exit 1
fi
/usr/bin/git -C "$source" pull --ff-only origin main
revision=$(/usr/bin/git -C "$source" rev-parse HEAD)
if [ "$revision" != "$(/usr/bin/git -C "$source" rev-parse FETCH_HEAD)" ]; then
    echo "River Test's build checkout and GitHub main differ." >&2
    exit 1
fi

echo "Building Stardew PBR $revision"
flags=(-c Release -t:Rebuild -p:DebugType=none -p:IncludeSourceRevisionInInformationalVersion=false "-p:GamePath=$runtime")
if [ -d "$build/refs" ]; then
    flags+=("-p:RestoreSources=$build/refs")
fi
"$dotnet" build "$source/src/StardewPBR.csproj" "${flags[@]}"
output="$source/src/bin/Release/net6.0"
test -s "$output/StardewPBR.dll"
test "$(/usr/bin/plutil -extract UniqueID raw "$output/manifest.json")" = "BallRoller.StardewPBR"

# Stage the complete mod away from Mods so SMAPI can never discover a second copy.
transaction="$(mktemp -d "$build/install.XXXXXXXX")"
cleanup() {
    if [ -d "$transaction/previous" ] && [ ! -e "$mod" ]; then
        mv "$transaction/previous" "$mod" || return
    fi
    rm -rf "$transaction"
}
trap cleanup EXIT
trap 'exit 1' INT TERM HUP
/usr/bin/ditto "$mod" "$transaction/next"
install -m 644 "$output/StardewPBR.dll" "$output/manifest.json" "$transaction/next/"
mv "$mod" "$transaction/previous"
mv "$transaction/next" "$mod"
echo "Installed Stardew PBR $revision"
