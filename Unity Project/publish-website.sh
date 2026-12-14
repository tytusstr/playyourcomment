#!/bin/bash
# Copies the latest website build (WebBuild) and the Unity project into ~/PlayYourCommentWebsite.
# Build files have content-based names, so a browser can never mix files from two versions.
# The previous version's build files are kept, because GitHub Pages lets browsers cache the
# page for 10 minutes; older ones are removed. Commit and push afterwards.
set -e
SRC="$(cd "$(dirname "$0")" && pwd)"
DST="$HOME/PlayYourCommentWebsite"
PREV_INDEX="$(cat "$DST/index.html" 2>/dev/null || true)"
mkdir -p "$DST/Build"
rsync -a "$SRC/WebBuild/Build/" "$DST/Build/"
if [ -d "$SRC/WebBuild/StreamingAssets" ]; then rsync -a --delete "$SRC/WebBuild/StreamingAssets/" "$DST/StreamingAssets/"; fi
cp "$SRC/WebBuild/index.html" "$DST/index.html"
mkdir -p "$DST/licenses" && cp "$SRC/WebBuild/licenses/"* "$DST/licenses/"
NEW_INDEX="$(cat "$DST/index.html")"
for f in "$DST"/Build/*; do
  name="$(basename "$f")"
  if ! grep -q "Build/$name" <<<"$NEW_INDEX" && ! grep -q "Build/$name" <<<"$PREV_INDEX"; then rm -f "$f"; fi
done
for d in Assets Packages ProjectSettings; do rsync -a --delete "$SRC/$d/" "$DST/Unity Project/$d/"; done
cp "$SRC/publish-website.sh" "$DST/Unity Project/"
echo "Build files now:"; ls "$DST/Build"
