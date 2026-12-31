#!/bin/bash
set -euo pipefail

script="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)/launch.sh"
settings="${XDG_CONFIG_HOME:-$HOME/.config}/stardew-pbr-launcher/settings.sh"
cache="${XDG_CACHE_HOME:-$HOME/.cache}/stardew-pbr-launcher"

die() { printf '%s\n' "$*" >&2; exit 1; }

# Existing Latest shortcuts pass game. No command may select a scene.
usage='Usage: bash launch.sh [--prepare|install]'
if [[ $# == 2 && $1 == game && $2 == --prepare ]]; then shift; fi
[[ $# -le 1 ]] || die "$usage"
readonly launch_action=${1-game}
case "$launch_action" in
    game|install|--prepare) ;;
    *) die "$usage" ;;
esac

platform=$(uname -s)
case "$platform" in
    Darwin) menu="$HOME/Applications/Stardew PBR"
            archive="$HOME/Library/Application Support/Stardew PBR/Previous launchers" ;;
    Linux)  menu="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
            archive="${XDG_STATE_HOME:-$HOME/.local/state}/stardew-pbr-launcher/retired" ;;
    *) die "The Unix launcher supports macOS and Linux." ;;
esac

# Match the complete generated file, including this checkout. A renamed,
# edited or symlinked shortcut might belong to a different installation.
shortcut_text() {
    local entry=$1 label=$2 desktop_script
    if [[ $platform == Darwin ]]; then
        printf '#!/bin/bash\nexec /bin/bash %q %q\n' "$script" "$entry"
    else
        desktop_script=$(printf '%s' "${script//%/%%}" | sed 's/[\\"$`]/\\\\\\&/g')
        printf '[Desktop Entry]\nType=Application\nName=%s\nExec=/bin/bash "%s" %s\nTerminal=true\nCategories=Game;\n' \
            "$label" "$desktop_script" "$entry"
    fi
}
shortcut_name() {
    if [[ $platform == Darwin ]]; then printf '%s.command' "$2"
    else printf 'stardew-pbr-%s.desktop' "$1"; fi
}
retire_shortcuts() {
    local desktop="$HOME/Desktop" entry label name file folder
    if [[ $platform == Linux ]] && command -v xdg-user-dir >/dev/null; then
        desktop=$(xdg-user-dir DESKTOP 2>/dev/null) || desktop="$HOME/Desktop"
    fi
    for entry in terrain objects; do
        if [[ $entry == terrain ]]; then label='Stardew PBR - Terrain Review'
        else label='Stardew PBR - Object Review'; fi
        name=$(shortcut_name "$entry" "$label")
        for file in "$menu/$name" "${desktop:-$HOME/Desktop}/$name"; do
            [[ -f $file ]] || continue
            if [[ -L $file ]] || ! shortcut_text "$entry" "$label" | cmp -s - "$file"; then
                printf 'Check this custom shortcut manually: %s\n' "$file" >&2
                continue
            fi
            if mkdir -p "$archive" && folder=$(mktemp -d "$archive/previous.XXXXXXXX") &&
                mv "$file" "$folder/$name.disabled"; then
                printf 'Archived %s in %s\n' "$file" "$folder"
            else
                printf 'Could not archive %s. Check it manually.\n' "$file" >&2
            fi
        done
    done
}

if [[ $launch_action == install ]]; then
    mkdir -p "$menu"
    label='Stardew PBR - Latest'
    latest="$menu/$(shortcut_name game "$label")"
    [[ ! -L $latest ]] || die "Check the existing shortcut link at $latest."
    shortcut_text game "$label" > "$latest"
    if [[ $platform == Darwin ]]; then chmod +x "$latest"; fi
    retire_shortcuts
    printf 'Installed %s in %s\n' "$label" "$menu"
    exit 0
fi

[[ -r $settings ]] || die "Configure your offline game paths in $settings first."
# This file is the machine owner's local launch settings.
# shellcheck source=/dev/null
source "$settings"
repo=$(cd -- "${repo:?Set repo in $settings}" && pwd -P)
game=${game:?Set game in $settings}
# Old settings can still supply a farm. An explicit empty latest_save opens the title.
if [[ -z ${latest_save+x} && -z ${latest_profile:-} && -n ${terrain_save:-} ]]; then
    game=${terrain_game:-$game}
    latest_profile=${terrain_profile:-}
    latest_save=$terrain_save
fi
profile=${latest_profile:-${profile:?Set profile in $settings}}
save=${latest_save:-}
startup=game
edits=${terrain_edits:-"$repo/terrain-edits"}
game=$(cd -- "$game" && pwd -P)
profile=$(cd -- "$profile" && pwd -P)
saves="$profile/StardewValley/Saves"
dotnet=${dotnet:-dotnet}
[[ -x $game/StardewModdingAPI && -f $game/StardewModdingAPI.dll ]] || die "The offline SMAPI game is missing in $game."
if [[ -n $save ]]; then
    startup=play
    case "$save" in
        .|..|*/*|*\\*) die "Set a local offline save folder name in $settings." ;;
    esac
    [[ -f $saves/$save/$save ]] || die "The configured offline save is missing in $saves."
fi

lock="$cache/launch-lock"
mkdir -p "$cache"
mkdir "$lock" 2>/dev/null || die "Another Stardew PBR launcher is starting or running."
trap 'rmdir "$lock"' EXIT
trap 'exit 1' HUP INT TERM
if [[ $launch_action == game ]] && command -v pgrep >/dev/null &&
    pgrep -f '(^|/)(StardewModdingAPI|Stardew Valley)( |$)' >/dev/null; then
    die "Close the running Stardew session before starting another."
fi
printf 'Checking the latest shared version...\n'
git -C "$repo" fetch --no-tags origin main
revision=$(git -C "$repo" rev-parse origin/main)
# A local main ahead of shared main may include newer approved geometry.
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
printf 'Stardew PBR - Latest ready (%s).\n' "$revision"
[[ $launch_action == --prepare ]] && exit 0
retire_shortcuts

cd -- "$game"
XDG_CONFIG_HOME="$profile" SMAPI_MODS_PATH="$mods" SMAPI_NO_TERMINAL=true \
    PBR_LAUNCH_MODE="$startup" PBR_LAUNCH_SAVE="$save" PBR_LAUNCH_SAVES="$saves" \
    PBR_LAUNCH_NOTES="$repo/world-notes.json" PBR_LAUNCH_TERRAIN_EDITS="$edits" \
    ./StardewModdingAPI
