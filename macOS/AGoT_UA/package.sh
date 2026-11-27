#!/bin/bash
set -euo pipefail

cd "$(dirname "$0")"

rm -f dist/AGoT_UA_macOS.zip

ditto -c -k --keepParent \
    dist/AGoT_UA.app \
    dist/AGoT_UA_macOS.zip

echo "Distribution prepared successfully."
