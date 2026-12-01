#!/usr/bin/env bash
# GitHub Release에 올린다: 다운로드 페이지(solo/Web/download)용 설치 파일(exe·dmg)과 게임 안 업데이트용 zip·서명된 목록(update.json).
# 사용: solo/Tools/build-release.sh 1.1.0  그다음  solo/Tools/release-download.sh v1.1.0 ["바뀐 점 메모"]
#   DRY_RUN=1 이면 올리지 않고 만들 것만 확인한다.
# 전제: macOS, gh 로그인, makensis(brew install makensis), 서명 키(~/.wizard-release/update_key.pem). 올리는 순간 켜져 있는 게임들이 새 버전을 보게 된다.
set -euo pipefail

TAG="${1:?태그를 주세요. 예: v1.1.0}"
NOTES="${2:-}"
REPO="nanjjang/algorithm_game"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILDS="$ROOT/Builds"
OUT="$(mktemp -d)"
trap 'rm -rf "$OUT"' EXIT

VER="${TAG#v}"
[[ "$TAG" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "태그는 v1.1.0 꼴이어야 합니다: $TAG"; exit 2; }
[ -f "$BUILDS/Windows/Wizard.exe" ] || { echo "Windows 빌드가 없습니다: $BUILDS/Windows"; exit 1; }
[ -d "$BUILDS/macOS/Wizard.app" ]   || { echo "macOS 빌드가 없습니다: $BUILDS/macOS/Wizard.app"; exit 1; }

# 빌드에 든 버전이 태그와 다르면 받은 게임이 끝없이 다시 업데이트하려 든다.
MACVER="$(/usr/bin/plutil -extract CFBundleShortVersionString raw "$BUILDS/macOS/Wizard.app/Contents/Info.plist")"
[ "$MACVER" = "$VER" ] || { echo "macOS 빌드의 버전($MACVER)이 $VER 이 아닙니다. build-release.sh $VER 를 먼저 돌리세요."; exit 1; }
LC_ALL=C /usr/bin/grep -aqF "$VER" "$BUILDS/Windows/Wizard_Data/globalgamemanagers" \
  || { echo "Windows 빌드의 버전이 $VER 이 아닙니다. build-release.sh $VER 를 먼저 돌리세요."; exit 1; }

"$ROOT/Tools/installer/make-installers.sh" "$VER"
INST="$BUILDS/installers"

echo "== Windows zip (게임 안 업데이트용)"
( cd "$BUILDS" && zip -qr "$OUT/Wizard-Windows.zip" Windows \
    -x '*.DS_Store' -x '*_BurstDebugInformation_DoNotShip*' )

echo "== macOS zip (게임 안 업데이트용, ditto: 실행 권한·서명 유지)"
/usr/bin/codesign --verify --deep --strict "$BUILDS/macOS/Wizard.app"
ditto -c -k --norsrc --keepParent "$BUILDS/macOS/Wizard.app" "$OUT/Wizard-macOS.zip"

echo "== 서명된 업데이트 목록"
python3 "$ROOT/Tools/make-update-json.py" "$VER" "https://github.com/$REPO/releases/download/$TAG" \
  "$OUT/Wizard-macOS.zip" "$OUT/Wizard-Windows.zip" "$OUT/update.json"

ls -lh "$OUT" "$INST"
if [ "${DRY_RUN:-0}" = "1" ]; then echo "DRY_RUN: 올리지 않았습니다"; exit 0; fi

echo "== GitHub Release $TAG 만들기"
gh release create "$TAG" -R "$REPO" \
  --title "$TAG" --notes "${NOTES:-$TAG}" --latest \
  "$INST/Wizard-Setup.exe" "$INST/Wizard.dmg" \
  "$OUT/Wizard-Windows.zip" "$OUT/Wizard-macOS.zip" "$OUT/update.json"

echo "완료: https://github.com/$REPO/releases/tag/$TAG"
