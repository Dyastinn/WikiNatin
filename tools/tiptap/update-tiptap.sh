#!/usr/bin/env bash
# Builds wwwroot/lib/tiptap/tiptap.js from the official packages. Needs no Node or npm.
# Run it only to update Tiptap: change the versions in tiptap.lock first.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=${1:-"$here/../../src/WikiNatin.Web/wwwroot/lib/tiptap"}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

while read -r name version integrity; do
    archive="$work/package.tgz"
    curl -sSfL --max-time 60 -o "$archive" "https://registry.npmjs.org/$name/-/${name##*/}-$version.tgz"

    # Stop if the download is not exactly the file the lock names.
    actual="sha512-$(openssl dgst -sha512 -binary "$archive" | base64 -w0)"
    if [[ "$actual" != "$integrity" ]]; then
        echo "Wrong checksum for $name $version" >&2
        exit 1
    fi

    mkdir -p "$work/node_modules/$name"
    tar -xzf "$archive" -C "$work/node_modules/$name" --strip-components=1
done < "$here/tiptap.lock"

cp "$here/tiptap-entry.js" "$work/entry.js"
mkdir -p "$out"
"$work/node_modules/@esbuild/linux-x64/bin/esbuild" "$work/entry.js" \
    --bundle --minify --format=esm --target=es2022 --legal-comments=eof --outfile="$out/tiptap.js"
