#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
managed="${ROR2_MANAGED_DIR:-$HOME/.local/share/Steam/steamapps/common/Risk of Rain 2/Risk of Rain 2_Data/Managed}"
dotnet restore --locked-mode -m:1 --disable-build-servers "$@"
dotnet build --configuration Release --no-restore -m:1 --disable-build-servers -warnaserror
dotnet tests/ChildSpawnFix.Tests/bin/Release/net11.0/ChildSpawnFix.Tests.dll \
    src/ChildSpawnFix/bin/Release/netstandard2.1/ChildSpawnFix.dll "$managed"
python3 scripts/package.py
