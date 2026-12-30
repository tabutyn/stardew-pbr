#!/bin/bash
set -euo pipefail

script="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)/launch.sh"
mode=${1:-game}
settings="${XDG_CONFIG_HOME:-$HOME/.config}/stardew-pbr-launcher/settings.sh"
cache="${XDG_CACHE_HOME:-$HOME/.cache}/stardew-pbr-launcher"

die() { printf '%s\n' "$*" >&2; exit 1; }

if [[ $mode == install ]]; then
    platform=$(uname -s)
    case "$platform" in
        Darwin) menu="$HOME/Applications/Stardew PBR" ;;
        Linux) menu="${XDG_DATA_HOME:-$HOME/.local/share}/applications" ;;
        *) die "The Unix shortcut installer supports macOS and Linux." ;;
    esac
    mkdir -p "$menu"
    entry=game
    name='Stardew PBR - Latest'
    if [[ $platform == Darwin ]]; then
        printf '#!/bin/bash\nexec /bin/bash %q %q\n' "$script" "$entry" > "$menu/$name.command"
        chmod +x "$menu/$name.command"
    else
        desktop_script=$(printf '%s' "${script//%/%%}" | sed 's/[\\"$`]/\\\\\\&/g')
        printf '[Desktop Entry]\nType=Application\nName=%s\nExec=/bin/bash "%s" %s\nTerminal=true\nCategories=Game;\n' \
            "$name" "$desktop_script" "$entry" > "$menu/stardew-pbr-$entry.desktop"
    fi
    printf 'Installed Stardew PBR - Latest in %s\n' "$menu"
    exit
fi

case "$mode" in
    game|terrain|objects) mode=game ;; # Old shortcuts enter the same world.
    --prepare) mode=game; set -- game --prepare ;;
    *) die "Usage: bash launch.sh [game] [--prepare], or bash launch.sh install." ;;
esac
case "${2:-}" in
    ''|--prepare) ;;
    *) die "Unknown option: $2" ;;
esac
[[ -r $settings ]] || die "Configure your offline game paths in $settings first."
# This file is the machine owner's local launch settings.
source "$settings"
repo=$(cd -- "${repo:?Set repo in $settings}" && pwd -P)
game=${game:?Set game in $settings}
profile=${profile:?Set profile in $settings}
save=
startup=game
edits=${terrain_edits:-"$repo/terrain-edits"}
if [[ -n ${latest_save:-} ]]; then
    profile=${latest_profile:-$profile}
    save=$latest_save
    startup=play
elif [[ -n ${terrain_save:-} ]]; then
    startup=play
    game=${terrain_game:-$game}
    profile=${terrain_profile:-$profile}
    save=$terrain_save
fi
game=$(cd -- "$game" && pwd -P)
profile=$(cd -- "$profile" && pwd -P)
saves="$profile/StardewValley/Saves"
dotnet=${dotnet:-dotnet}
[[ -x $game/StardewModdingAPI && -f $game/StardewModdingAPI.dll ]] || die "The offline SMAPI game is missing in $game."
if [[ $startup != game ]]; then
    case "$save" in
        ''|.|..|*/*|*\\*) die "Set a local offline save folder name in $settings." ;;
    esac
    [[ -f $saves/$save/$save ]] || die "The configured offline save is missing in $saves."
fi

lock="$cache/launch-lock"
mkdir -p "$cache"
mkdir "$lock" 2>/dev/null || die "Another Stardew PBR launcher is starting or running."
trap 'rmdir "$lock"' EXIT
trap 'exit 1' HUP INT TERM
if [[ "${2:-}" != --prepare ]] && command -v pgrep >/dev/null &&
    pgrep -f '(^|/)(StardewModdingAPI|Stardew Valley)( |$)' >/dev/null; then
    die "Close the running Stardew session before starting another."
fi
printf 'Checking the latest shared version...\n'
git -C "$repo" fetch --no-tags origin main
revision=$(git -C "$repo" rev-parse origin/main)
# Use a committed local review build when it contains all of shared
# main. Never mix newer review decisions with older geometry on launch.
if [[ $(git -C "$repo" symbolic-ref --quiet --short HEAD || true) == main ]]; then
    if git -C "$repo" merge-base --is-ancestor "$revision" HEAD; then
        revision=$(git -C "$repo" rev-parse HEAD)
    elif git -C "$repo" merge-base --is-ancestor HEAD "$revision" &&
        git -C "$repo" read-tree --dry-run -m -u HEAD "$revision" 2>/dev/null; then
        git -C "$repo" merge --ff-only --no-autostash "$revision"
    else
        printf 'Keeping this checkout and local drafts unchanged. Using shared build %s with local notes and terrain.\n' "$revision"
    fi
fi
build="$cache/builds/$revision"
mods="$build/Mods"
mod="$mods/StardewPBR"
if [[ ! -f $build/ready || ! -s $mod/StardewPBR.dll || ! -f $mod/manifest.json ]]; then
    printf 'Building %s...\n' "$revision"
    mkdir -p "$build/Source" "$mod"
    git -C "$repo" archive "$revision" | tar -xf - -C "$build/Source"
    "$dotnet" build "$build/Source/src/StardewPBR.csproj" -c Release "-p:GamePath=$game" \
        -p:DebugType=none -p:IncludeSourceRevisionInInformationalVersion=false -p:NuGetAudit=false -o "$mod"
    printf '%s\n' "$revision" > "$build/ready"
fi
printf 'Stardew PBR %s ready (%s).\n' "$mode" "$revision"
[[ ${2:-} == --prepare ]] && exit 0

cd -- "$game"
XDG_CONFIG_HOME="$profile" SMAPI_MODS_PATH="$mods" SMAPI_NO_TERMINAL=true \
    PBR_LAUNCH_MODE="$startup" PBR_LAUNCH_SAVE="$save" PBR_LAUNCH_SAVES="$saves" \
    PBR_LAUNCH_NOTES="$repo/world-notes.json" PBR_LAUNCH_TERRAIN_EDITS="$edits" \
    ./StardewModdingAPI
