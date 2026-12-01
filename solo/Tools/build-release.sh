#!/usr/bin/env bash
# 배포용 빌드: 버전 번호를 정하고 macOS(유니버설)·Windows(x64)를 차례로 빌드한다. 맥에서 돌린다.
# 사용: solo/Tools/build-release.sh 1.1.0
# 결과: solo/Builds/macOS/Wizard.app, solo/Builds/Windows/. 앞 빌드는 Builds/old-<시각>으로 옮긴다. 올리기는 release-download.sh.
set -euo pipefail

VER="${1:?버전을 주세요. 예: 1.1.0}"
[[ "$VER" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "버전은 1.1.0 꼴이어야 합니다: $VER"; exit 2; }
. "$(dirname "${BASH_SOURCE[0]}")/unity-common.sh"
unity_precheck || exit 2
B="$SOLO_ROOT/Builds"
mkdir -p "$B" "$UNITY_LOG_DIR"

# 게임이 자기 버전으로 아는 값(Application.version)
/usr/bin/sed -i '' -E "s/^  bundleVersion: .*/  bundleVersion: $VER/" "$SOLO_ROOT/ProjectSettings/ProjectSettings.asset"

OLD="$B/old-$(date +%Y-%m-%d-%H%M%S)"
for f in Windows macOS Wizard-Windows.zip Wizard-macOS.zip; do
  if [ -e "$B/$f" ]; then mkdir -p "$OLD"; /bin/mv "$B/$f" "$OLD/"; fi
done
mkdir -p "$B/macOS"

echo "== macOS"
"$UNITY_EXE" -batchmode -quit -projectPath "$SOLO_ROOT" -buildTarget StandaloneOSX \
  -buildOSXUniversalPlayer "$B/macOS/Wizard.app" -logFile "$UNITY_LOG_DIR/build-macos.log"
/usr/bin/codesign --force --deep -s - "$B/macOS/Wizard.app"
/usr/bin/codesign --verify --deep --strict "$B/macOS/Wizard.app"

echo "== Windows"
"$UNITY_EXE" -batchmode -quit -projectPath "$SOLO_ROOT" \
  -executeMethod Wizard.Solo.EditorTools.WindowsBuild.Build -logFile "$UNITY_LOG_DIR/build-windows.log"
[ -f "$B/Windows/Wizard.exe" ] || { echo "Windows 빌드가 없습니다"; exit 1; }

echo "== zip"
/usr/bin/ditto -c -k --norsrc --keepParent "$B/macOS/Wizard.app" "$B/Wizard-macOS.zip"
( cd "$B" && /usr/bin/zip -qr Wizard-Windows.zip Windows -x '*.DS_Store' -x '*_BurstDebugInformation_DoNotShip*' )
/bin/ls -lh "$B"/*.zip
