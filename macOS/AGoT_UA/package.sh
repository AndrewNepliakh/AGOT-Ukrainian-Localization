#!/bin/bash

set -euo pipefail

cd "$(dirname "$0")"

DIST="dist/AGoT_UA_macOS"

mkdir -p "$DIST/bin/arm64"
mkdir -p "$DIST/bin/x64"

# Copy installers
cp publish/osx-arm64/AGoT_UA "$DIST/bin/arm64/"
cp publish/osx-x64/AGoT_UA "$DIST/bin/x64/"

# Install launcher
cat > "$DIST/Install.command" <<'EOF'
#!/bin/bash

cd "$(dirname "$0")"

if [[ "$(sysctl -n hw.optional.arm64 2>/dev/null)" == "1" ]]; then
    exec ./bin/arm64/AGoT_UA
else
    exec ./bin/x64/AGoT_UA
fi
EOF

# Uninstall launcher
cat > "$DIST/Uninstall.command" <<'EOF'
#!/bin/bash

cd "$(dirname "$0")"

if [[ "$(sysctl -n hw.optional.arm64 2>/dev/null)" == "1" ]]; then
    exec ./bin/arm64/AGoT_UA --restore
else
    exec ./bin/x64/AGoT_UA --restore
fi
EOF

# Executable permissions
chmod +x "$DIST/Install.command"
chmod +x "$DIST/Uninstall.command"
chmod +x "$DIST/bin/arm64/AGoT_UA"
chmod +x "$DIST/bin/x64/AGoT_UA"

cp README.md "$DIST/README.md"
cp -R Licenses "$DIST/"

ditto -c -k --sequesterRsrc --keepParent \
    "$DIST" \
    "dist/AGoT_UA_macOS.zip"

echo "Distribution prepared successfully."