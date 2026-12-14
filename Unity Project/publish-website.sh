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
if [ -d "$SRC/WebBuild/joined" ]; then mkdir -p "$DST/joined" && cp "$SRC/WebBuild/joined/index.html" "$DST/joined/index.html"; fi
NEW_INDEX="$(cat "$DST/index.html")"
for f in "$DST"/Build/*; do
  name="$(basename "$f")"
  if ! grep -q "Build/$name" <<<"$NEW_INDEX" && ! grep -q "Build/$name" <<<"$PREV_INDEX"; then rm -f "$f"; fi
done
# Photon's SDK (Assets/Photon) is left out: its license lets us use it in the game but not
# give its code out. To build from this copy, download Photon Fusion 2 into Assets/Photon first.
rsync -a --delete --delete-excluded --exclude "/Photon/" --exclude "/Photon.meta" "$SRC/Assets/" "$DST/Unity Project/Assets/"
for d in Packages ProjectSettings; do rsync -a --delete "$SRC/$d/" "$DST/Unity Project/$d/"; done
cat > "$DST/Unity Project/PHOTON.txt" <<'EOF'
The Photon Fusion SDK is not included here (Photon's license doesn't allow sharing it).
To build this project, download Photon Fusion 2 (2.1.x) from photonengine.com into Assets/Photon,
then set your own App ID in Assets/Photon/Fusion/Resources/PhotonAppSettings.asset.
EOF
cp "$SRC/publish-website.sh" "$DST/Unity Project/"
echo "Build files now:"; ls "$DST/Build"
