#!/bin/sh
set -eu

repo_root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
project_dir="$repo_root/game"
godot_bin=${GODOT_BIN:-/Applications/Godot_mono.app/Contents/MacOS/Godot}
godot_version=$("$godot_bin" --version)
template_version=${godot_version%%.official.*}
installed_template="$HOME/Library/Application Support/Godot/export_templates/$template_version/macos.zip"

if [ ! -f "$installed_template" ]; then
    printf '找不到 Godot 的导出模板\n%s\n' "$installed_template" >&2
    exit 1
fi

cache_dir="$project_dir/.godot"
mkdir -p "$cache_dir" "$repo_root/dist/macos"
template_stage=$(mktemp -d "$cache_dir/macos-template.XXXXXX")
trap 'rm -rf "$template_stage"' EXIT
unzip -q "$installed_template" -d "$template_stage"

bin_dir="$template_stage/macos_template.app/Contents/MacOS"
for build in debug release; do
    universal_binary="$bin_dir/godot_macos_$build.universal"
    arm64_binary="$bin_dir/godot_macos_$build.arm64"
    lipo "$universal_binary" -thin arm64 -output "$arm64_binary"
    chmod +x "$arm64_binary"
    rm "$universal_binary"
done

(
    cd "$template_stage"
    zip -qr "$template_stage/macos-arm64.zip" macos_template.app
)
mv -f "$template_stage/macos-arm64.zip" "$cache_dir/macos-arm64.zip"

output=${1:-$repo_root/dist/macos/PeakRacing.zip}
case "$output" in
    /*) ;;
    *) output="$PWD/$output" ;;
esac

case "$output" in
    *.dmg)
        staging="$template_stage/disk-image"
        mkdir -p "$staging"
        "$godot_bin" --headless --path "$project_dir" --export-release macOS "$staging/Peak Racing.app"
        ln -s /Applications "$staging/Applications"
        hdiutil create -ov -volname 'Peak Racing' -srcfolder "$staging" -format UDZO "$output"
        ;;
    *) "$godot_bin" --headless --path "$project_dir" --export-release macOS "$output" ;;
esac
