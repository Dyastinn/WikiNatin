#!/usr/bin/env bash
# Packs the app for a server without Docker, as wikinatin-linux.tar.gz:
#   linux/package.sh <folder to put it in>
# It has no .NET in it, so it runs on Intel and ARM, and Ubuntu keeps .NET up to date. Used by .github/workflows/release.yml.
set -euo pipefail
output=$(realpath "$1")
cd "$(dirname "$0")/.."

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
dotnet publish src/WikiNatin.Web -c Release -o "$work/wikinatin"
rm -f "$work/wikinatin/appsettings.Development.json"
# The image library comes for every system there is, which is most of the download.
find "$work/wikinatin/runtimes" -mindepth 1 -maxdepth 1 ! -name linux-x64 ! -name linux-arm64 ! -name unix ! -name linux -exec rm -rf {} +
mkdir "$work/wikinatin/linux"
cp LICENSE "$work/wikinatin"
cp linux/wikinatin linux/wikinatin.env linux/*.service linux/*.timer docker/backup.sh "$work/wikinatin/linux"
tar -C "$work" --owner=0 --group=0 --mode=u=rwX,go=rX -czf "$output/wikinatin-linux.tar.gz" wikinatin
