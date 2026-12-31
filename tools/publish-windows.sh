#!/usr/bin/env bash
# Build from Git Bash on Windows or cross-compile from a .NET 10 SDK.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
mkdir -p artifacts
output=$(mktemp -d artifacts/ForgeVision-win-x64.XXXXXXXX)
dotnet publish src/ForgeVision.Desktop/ForgeVision.Desktop.csproj \
    -c Release -r win-x64 --self-contained true -m:1 \
    -p:PublishTrimmed=false -p:PublishSingleFile=false -p:UseSharedCompilation=false \
    -p:DebugType=None -p:DebugSymbols=false -o "$output"
(
    cd "$output"
    for file in ForgeVision.Desktop.exe ForgeVision.Desktop.dll ForgeVision.Desktop.deps.json \
        ForgeVision.Desktop.runtimeconfig.json coreclr.dll PresentationFramework.dll \
        e_sqlite3.dll OpenCvSharpExtern.dll onnxruntime.dll Workstation.UaClient.dll; do
        if [[ ! -s "$file" ]]; then
            echo "Missing required file: $file" >&2
            exit 1
        fi
    done
    if find . -type f \( -iname '*.onnx' -o -iname '*.db*' -o -iname '*.sqlite' -o -iname '*.sqlite3' -o -iname '*.sqlite-*' -o -iname '*.sqlite3-*' -o -iname '*.pdb' \) -print -quit | grep -q .; then
        echo "Unexpected model, database or debug symbols." >&2
        exit 1
    fi
    cp ../../docs/demo.md DEMO.md
    printf '%s\r\n' '@echo off' 'cd /d "%~dp0"' 'start "" "ForgeVision.Desktop.exe" --demo' > Demo.cmd
    find . -type f ! -name SHA256SUMS -print0 | LC_ALL=C sort -z | xargs -0 sha256sum > SHA256SUMS
    sha256sum -c --quiet SHA256SUMS
)
echo "Windows x64 folder: $output"
echo "Start Demo.cmd on Windows to use the separate demo history."
