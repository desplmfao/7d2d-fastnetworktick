#!/usr/bin/env bash

set -euo pipefail

cd "$(dirname "$0")/.."

dotnet build mod/FastNetworkTick.csproj -c Release

out=build/release/FastNetworkTick
rm -rf "$out"
mkdir -p "$out/Config"

cp build/FastNetworkTick/FastNetworkTick.dll "$out/"
cp build/FastNetworkTick/ModInfo.xml "$out/"
cp build/FastNetworkTick/fastnetworktick.xml "$out/"
cp build/FastNetworkTick/Config/Localization.csv "$out/Config/"
cp LICENSE-MIT LICENSE-APACHE "$out/"

(cd build/release && rm -f FastNetworkTick.zip && zip -qr FastNetworkTick.zip FastNetworkTick)

(cd "$out" && sha256sum FastNetworkTick.dll > ../FastNetworkTick.dll.sha256)
(cd build/release && sha256sum FastNetworkTick.zip > FastNetworkTick.zip.sha256)

echo "release folder: $out"
echo "zip:            build/release/FastNetworkTick.zip"
echo "checksums:      build/release/FastNetworkTick.dll.sha256  build/release/FastNetworkTick.zip.sha256"
