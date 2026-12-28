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
    for entry in game terrain objects; do
        case "$entry" in
            game) name='Stardew PBR - Latest' ;;
            terrain) name='Stardew PBR - Terrain Review' ;;
            objects) name='Stardew PBR - Object Review' ;;
        esac
        if [[ $platform == Darwin ]]; then
            printf '#!/bin/bash\nexec /bin/bash %q %q\n' "$script" "$entry" > "$menu/$name.command"
            chmod +x "$menu/$name.command"
        else
            desktop_script=$(printf '%s' "${script//%/%%}" | sed 's/[\\"$`]/\\\\\\&/g')
            printf '[Desktop Entry]\nType=Application\nName=%s\nExec=/bin/bash "%s" %s\nTerminal=true\nCategories=Game;\n' \
                "$name" "$desktop_script" "$entry" > "$menu/stardew-pbr-$entry.desktop"
        fi
    done
    printf 'Installed the three Stardew PBR launchers in %s\n' "$menu"
    exit
fi

case "$mode" in
    game|terrain|objects) ;;
    *) die "Usage: bash launch.sh [game|terrain|objects] [--prepare], or bash launch.sh install." ;;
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
save=${save:-}
startup=$mode
edits=${terrain_edits:-"$repo/terrain-edits"}
if [[ $mode == game && -n ${latest_save:-} ]]; then
    profile=${latest_profile:-$profile}
    save=$latest_save
    startup=play
elif [[ $mode == terrain ]]; then
    game=${terrain_game:-$game}
    profile=${terrain_profile:-$profile}
    save=${terrain_save:-$save}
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
printf 'Checking the latest shared version...\n'
git -C "$repo" fetch --no-tags origin main
revision=$(git -C "$repo" rev-parse origin/main)
# The mod archive is immutable, but the editor reads drafts in the
# checkout. Bring tracked terrain forward while preserving local edits.
if [[ $(git -C "$repo" symbolic-ref --quiet --short HEAD || true) == main ]] &&
    ! git -C "$repo" merge --ff-only "$revision"; then
    die "Shared main overlaps local work in $repo. Resolve the checkout before launching with the latest terrain."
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
