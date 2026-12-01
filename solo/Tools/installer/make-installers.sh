#!/usr/bin/env bash
# solo/Builds의 빌드로 설치 파일(Windows exe, macOS dmg)을 만든다. macOS에서 실행한다.
# 사용: solo/Tools/installer/make-installers.sh 1.0.0
# 전제: brew install makensis
set -euo pipefail

VERSION="${1:?버전을 주세요. 예: 1.0.0}"
HERE="$(cd "$(dirname "$0")" && pwd)"
BUILDS="$(cd "$HERE/../.." && pwd)/Builds"
OUT="$BUILDS/installers"

[ -f "$BUILDS/Windows/Wizard.exe" ] || { echo "Windows 빌드가 없습니다: $BUILDS/Windows"; exit 1; }
[ -d "$BUILDS/macOS/Wizard.app" ]   || { echo "macOS 빌드가 없습니다: $BUILDS/macOS/Wizard.app"; exit 1; }
mkdir -p "$OUT"

echo "== Windows 설치 파일"
LC_ALL=en_US.UTF-8 makensis -V2 -DSRC="$BUILDS/Windows" -DOUT="$OUT/Wizard-Setup.exe" -DVERSION="$VERSION" "$HERE/wizard.nsi"

echo "== macOS dmg"
STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
ditto "$BUILDS/macOS/Wizard.app" "$STAGE/Wizard.app"
ln -s /Applications "$STAGE/Applications"
cp "$HERE/설치 경고 해결 방법.txt" "$STAGE/"
hdiutil create -quiet -ov -volname "Wizard" -srcfolder "$STAGE" -format UDZO "$OUT/Wizard.dmg"

ls -lh "$OUT"
