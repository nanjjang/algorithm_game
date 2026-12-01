# 17. 앱 안 업데이트

메인 메뉴 위 띠의 [업데이트 x.y.z]를 누르면 게임이 새 버전을 받고, 확인하고, 다시 켜지며 바뀐다. 새 버전이 없으면 단추가 보이지 않는다.
저장(솔로 프로필·설정·로그인)은 사용자 폴더에 있어 그대로 남는다. `companyName`·`productName`을 바꾸면 저장 자리가 바뀌므로 바꾸지 않는다.

## 배포하기

1. `solo/Tools/build-release.sh 1.1.0` — 버전 번호를 넣고 두 플랫폼을 빌드한다(`ProjectSettings`의 `bundleVersion`이 바뀐다).
2. `DRY_RUN=1 solo/Tools/release-download.sh v1.1.0` — 올리지 않고 검사만.
3. `solo/Tools/release-download.sh v1.1.0 "바뀐 점"` — GitHub Release에 설치 파일(`Wizard-Setup.exe`·`Wizard.dmg`, 다운로드 페이지용)과 zip 둘·`update.json`(게임 안 업데이트용)을 올린다. `makensis`가 있어야 한다(`brew install makensis`). 이때부터 게임들이 새 버전을 본다.

버전은 늘 올라가야 한다(더 낮은 버전으로는 바뀌지 않는다).

## 서명 키

- 개인 키: `~/.wizard-release/update_key.pem`(RSA 3072, 이 맥에만 있다). 저장소·메신저에 올리지 않는다. 안전한 곳에 사본을 하나 둔다.
- 공개 키: `Assets/Resources/DataSolo/Update.json`.
- 키를 잃거나 바꾸면 이미 설치된 게임은 자동 업데이트를 받지 못한다(직접 다시 받아야 한다). 키가 새면 남이 만든 파일을 업데이트로 내보낼 수 있다.

## 동작

| 단계 | 코드 |
|---|---|
| 확인: 켤 때와 메인 메뉴에서 한 시간마다 최신 릴리스의 `update.json`을 읽는다. 서명이 맞고 더 새 버전일 때만 알린다 | `AppUpdater`, `UpdateManifest` |
| 받기: 크기와 SHA-256이 서명된 목록과 같아야 한다. 저장 폴더의 `updates/`에 푼다. 맥은 `codesign --verify`도 한다 | `AppUpdater.Download`, `UpdateInstaller.Extract` |
| 바꾸기: 풀어 둔 **새 버전**을 `-batchmode -applyUpdate`로 띄우고 게임은 꺼진다. 새 버전이 옛 파일을 옆으로 옮기고 자기를 복사한 뒤 다시 켠다. 실패하면 되돌리고 옛 버전을 켠다 | `UpdateInstaller.RunFromCommandLine` |
| 단추 | `Screens/Start/UpdateButton` |

- 윈도우는 새 버전에 든 파일만 바꾼다(`Uninstall.exe` 같은 것은 남는다).
- 맥에서 dmg 안이나 다운로드 폴더에서 바로 연 앱(App Translocation)은 바꿀 수 없어 "옮겨야 업데이트됨"이 뜬다. `응용 프로그램`으로 옮기면 된다.
- 에디터·테스트·전용 서버에서는 돌지 않는다.

## 올리기 전 시험

`Wizard.app/Contents/MacOS/Wizard Solo -updateFeed file:///…/update.json` — 로컬 목록을 읽는다(서명은 똑같이 확인한다). `-updateNow`를 더하면 단추를 누른 것처럼 끝까지 간다(로컬 목록일 때만).
