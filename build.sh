#!/bin/bash
# Local build of SRCoop against BepInEx 5 and a UnityEngine stub.
# Produces: out/SRCoop.dll (net35)
set -e
cd "$(dirname "$0")"

ROOT="$(pwd)"
SDK_DIR="$HOME/.dotnet-sdk"
LIBS_DIR="$ROOT/Libs/BepInEx"
STUB_OUT="$ROOT/buildtools/out"

mkdir -p "$SDK_DIR"

if [ ! -x "$SDK_DIR/dotnet" ]; then
  echo "[build] downloading dotnet SDK 8.0.404"
  curl -sSL --retry 3 -o /tmp/dotnet.tar.gz \
    https://builds.dotnet.microsoft.com/dotnet/Sdk/8.0.404/dotnet-sdk-8.0.404-linux-x64.tar.gz
  tar -xzf /tmp/dotnet.tar.gz -C "$SDK_DIR"
fi
export PATH="$SDK_DIR:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1

BEPEX_VERSION=5.4.23.5
BEPEX_ASSET=BepInEx_win_x64_${BEPEX_VERSION}.zip

if [ ! -f "$LIBS_DIR/BepInEx.dll" ]; then
  echo "[build] downloading BepInEx $BEPEX_VERSION"
  mkdir -p /tmp/bepinex "$LIBS_DIR"
  curl -sSL --retry 3 -o /tmp/bepinex.zip \
    "https://github.com/BepInEx/BepInEx/releases/download/v${BEPEX_VERSION}/${BEPEX_ASSET}"
  unzip -qo /tmp/bepinex.zip -d /tmp/bepinex
  find /tmp/bepinex -name BepInEx.dll -print0 | xargs -0 -I{} cp {} "$LIBS_DIR/"
  find /tmp/bepinex -name 0Harmony.dll -print0 | xargs -0 -I{} cp {} "$LIBS_DIR/"
  ls -la "$LIBS_DIR"
fi

# Which UnityEngine assembly names does BepInEx.dll reference?
NEED_CORE="$(python3 - <<'EOF'
try:
    import dnfile
except ImportError:
    import subprocess, sys
    ok = False
    for extra in ([], ['--break-system-packages'], ['--user']):
        try:
            subprocess.check_call([sys.executable, '-m', 'pip', 'install', '-q'] + extra + ['dnfile'])
            ok = True
            break
        except Exception:
            pass
    if not ok:
        raise SystemExit('dnfile unavailable')
    import dnfile
pe = dnfile.dnPE('Libs/BepInEx/BepInEx.dll')
names = set()
tables = pe.net.mdtables
if tables is not None and tables.AssemblyRef is not None:
    for row in tables.AssemblyRef.rows:
        names.add(str(row.Name))
print('1' if 'UnityEngine.CoreModule' in names else '0')
EOF
)"
echo "[build] BepInEx.dll needs CoreModule: $NEED_CORE"

# Compile the UnityEngine stub (small surface only, never shipped).
mkdir -p "$STUB_OUT"
dotnet build buildtools/UnityStub.csproj -c Release -o "$STUB_OUT" -nologo -v q

if [ "$NEED_CORE" = "1" ]; then
  dotnet build buildtools/UnityStub.csproj -c Release -o "$STUB_OUT" -nologo -v q \
    -p:AssemblyName=UnityEngine.CoreModule
fi

# The mod itself.
dotnet build src/SRCoop.csproj -c Release -o "$ROOT/out" -nologo -v q \
  -p:BepInExDir="$LIBS_DIR" -p:StubDir="$STUB_OUT"

ls -la "$ROOT/out"
