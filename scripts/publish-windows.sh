#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dotnet_cmd="${CHINA1_DOTNET:-dotnet}"
version="0.2.0"
publish="$root/artifacts/publish/win-x64"
package="$root/artifacts/package/China1-$version-windows-x64"
archive="$root/dist/China1-$version-windows-x64.zip"

rm -rf "$publish" "$root/artifacts/package"
mkdir -p "$publish" "$package" "$root/dist"

"$dotnet_cmd" publish "$root/src/China1.Desktop/China1.Desktop.csproj" -c Release -r win-x64 --self-contained true -o "$publish"
rm -f "$publish"/*.pdb "$publish"/*.xml

test -f "$publish/China1.exe"
test -f "$publish/Web/index.html"
test -f "$publish/Web/app.css"
test -f "$publish/Web/app.js"
test -f "$publish/Web/data/event-catalogue.json"
test -f "$publish/Web/data/boss-catalogue.json"
test -f "$publish/Web/data/class-formulas.json"
test -f "$publish/Web/models/xp-tracker.js"
test -f "$publish/Web/models/dps-tracker.js"
test -f "$publish/Web/models/build-advisor.js"

cp -a "$publish/." "$package/"
cp "$root/README.md" "$package/README.md"
cp "$root/docs/verification.md" "$package/VERIFICATION.md"
cp "$root/docs/migration-audit.md" "$package/MIGRATION-AUDIT.md"

rm -f "$archive" "$archive.sha256"
(cd "$root/artifacts/package" && zip -q -r -9 "$archive" "$(basename "$package")")
sha256sum "$archive" > "$archive.sha256"
echo "$archive"
cat "$archive.sha256"
