#!/usr/bin/env bash
# Packs what someone needs to install WikiNatin, without the source code, as wikinatin.tar.gz:
#   docker/package.sh <image> <folder to put it in>
# The same compose.yaml, but it downloads the image instead of building it. Used by .github/workflows/release.yml.
set -euo pipefail
image=$1
output=$(realpath "$2")
cd "$(dirname "$0")/.."

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/wikinatin"
cp --parents LICENSE .env.example docker/Caddyfile docker/start-db.sh docker/backup.sh backups/.gitignore certs/.gitignore "$work/wikinatin"
awk -v image="$image" '
    /^    build:$/ { print "    image: " image; inside = 1; next }
    inside && /^      / { next }
    { inside = 0; print }' compose.yaml > "$work/wikinatin/compose.yaml"
grep -qF "    image: $image" "$work/wikinatin/compose.yaml" || { echo "compose.yaml has no build to replace" >&2; exit 1; }

tar -C "$work" --owner=0 --group=0 --mode=u=rwX,go=rX -czf "$output/wikinatin.tar.gz" wikinatin
