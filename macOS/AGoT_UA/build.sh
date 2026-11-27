#!/bin/bash

set -euo pipefail

cd "$(dirname "$0")"

for RID in osx-arm64 osx-x64; do
    echo "Building $RID..."

    dotnet publish \
        -c Release \
        -r "$RID" \
        --self-contained true \
        -p:DebugType=None \
        -p:DebugSymbols=false \
        -o "publish/$RID"

    rm -f "publish/$RID/AGoT_UA.pdb"
done

echo "Build completed successfully."