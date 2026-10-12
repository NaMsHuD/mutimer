#!/usr/bin/env bash
set -euo pipefail
mutimer_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$mutimer_root"
mutimer_dotnet="${MUTIMER_DOTNET:-dotnet}"
export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$mutimer_root/.cache/dotnet}"
export NUGET_PACKAGES="${NUGET_PACKAGES:-$mutimer_root/.cache/nuget}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
python3 scripts/build-catalogue.py
python3 scripts/sync-web.py
"$mutimer_dotnet" restore src/MuTimer.Desktop/MuTimer.Desktop.csproj -r win-x64 --locked-mode
"$mutimer_dotnet" publish src/MuTimer.Desktop/MuTimer.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts/publish/MuTimer
cp README.md artifacts/publish/MuTimer/README.md
mkdir -p artifacts/publish/MuTimer/docs artifacts/publish/MuTimer/data
cp -R docs/. artifacts/publish/MuTimer/docs/
cp data/dungeon-regions.json artifacts/publish/MuTimer/data/
python3 - <<'PY'
from pathlib import Path
import zipfile, hashlib
root = Path('artifacts/publish')
archive = Path('artifacts/MuTimer-windows-x64.zip')
with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as output:
    for item in sorted((root / 'MuTimer').rglob('*')):
        if item.is_file(): output.write(item, item.relative_to(root))
digest = hashlib.sha256()
with archive.open('rb') as file:
    while chunk := file.read(1024 * 1024): digest.update(chunk)
Path(str(archive) + '.sha256').write_text(digest.hexdigest() + '  ' + archive.name + '\n')
print(archive)
print('SHA256 ' + digest.hexdigest())
PY
