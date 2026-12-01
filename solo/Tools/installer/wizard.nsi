; Windows 설치 프로그램. make-installers.sh가 부른다.
; 필요한 정의: SRC(Windows 빌드 폴더), OUT(만들 exe), VERSION
; 관리자 권한 없이 현재 사용자에게만 설치한다.
Unicode true
SetCompressor /SOLID lzma

!include "MUI2.nsh"

!define APP_NAME "엄청엄청 위대한 마법사 키우기"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Wizard"

Name "${APP_NAME}"
OutFile "${OUT}"
InstallDir "$LOCALAPPDATA\Programs\Wizard"
RequestExecutionLevel user

!define MUI_FINISHPAGE_RUN "$INSTDIR\Wizard.exe"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Korean"

Section
  SetOutPath "$INSTDIR"
  File /r /x ".DS_Store" /x "._*" /x "*_BurstDebugInformation_DoNotShip" "${SRC}/*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\Wizard.exe"
  CreateShortcut "$SMPROGRAMS\${APP_NAME}.lnk" "$INSTDIR\Wizard.exe"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\Wizard.exe"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
SectionEnd

; 설치한 것만 지운다. 진행 저장은 사용자 데이터 폴더에 있어 남는다.
Section "Uninstall"
  Delete "$DESKTOP\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}.lnk"
  RMDir /r "$INSTDIR\Wizard_Data"
  RMDir /r "$INSTDIR\MonoBleedingEdge"
  RMDir /r "$INSTDIR\D3D12"
  Delete "$INSTDIR\Wizard.exe"
  Delete "$INSTDIR\UnityPlayer.dll"
  Delete "$INSTDIR\UnityCrashHandler64.exe"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINST_KEY}"
SectionEnd
