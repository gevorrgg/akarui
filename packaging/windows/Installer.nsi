; Compile the copy in the build folder created by prepare-installer.mjs.
Unicode true
RequestExecutionLevel user
ManifestSupportedOS all
ManifestDPIAware true
SetCompressor zlib
!include "Release.nsh"
!include "MUI2.nsh"
!include "WinVer.nsh"
!include "x64.nsh"
!include "WordFunc.nsh"

!define INSTALL_ROOT "$LOCALAPPDATA\Programs\Akarui"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Akarui"
Name "Akarui"
OutFile "Akarui-windows-${ARCH}-setup.exe"
InstallDir "${INSTALL_ROOT}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Akarui"
VIAddVersionKey "FileDescription" "Akarui Setup (${ARCH})"
VIAddVersionKey "CompanyName" "Akarui"
VIAddVersionKey "LegalCopyright" "Akarui"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"

!define MUI_ICON "Akarui\Assets\Akarui.ico"
!define MUI_UNICON "Akarui\Assets\Akarui.ico"
!define MUI_WELCOMEPAGE_TITLE "Install Akarui ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Setup will install Akarui for your Windows account and add it to the Start menu.$\r$\n$\r$\nClose Akarui before updating. Your progress and settings will stay in place."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Akarui.exe"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "Remove Akarui from this account? Your progress and settings will stay on this computer."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; The installer and uninstaller share a fixed location, separate from the
; learner's LocalAppData\Akarui folder, even with a command-line /D override.
!macro PrepareAccount
  SetShellVarContext current
  SetRegView 64
  StrCpy $INSTDIR "${INSTALL_ROOT}"
  IfFileExists "$INSTDIR\Akarui.exe" 0 ready
  checkOpen:
    ClearErrors
    FileOpen $0 "$INSTDIR\Akarui.exe" a
    IfErrors busy
    FileClose $0
    Goto ready
  busy:
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Close Akarui before continuing." /SD IDCANCEL IDRETRY checkOpen
    Abort
  ready:
!macroend

Function .onInit
  ${IfNot} ${AtLeastBuild} 19041
    MessageBox MB_OK|MB_ICONSTOP "Akarui needs Windows 10 build 19041 or later." /SD IDOK
    Abort
  ${EndIf}
  !if "${ARCH}" == "x64"
    ${IfNot} ${IsNativeAMD64}
  !else
    ${IfNot} ${IsNativeARM64}
  !endif
    MessageBox MB_OK|MB_ICONSTOP "This installer is for ${ARCH} PCs. Download the other Windows installer." /SD IDOK
    Abort
  ${EndIf}
  !insertmacro PrepareAccount
  ; Only one uninstaller may own the application files and Start shortcut.
  ReadRegStr $0 HKCU "Software\Akarui\Installer" "MsiVersion"
  ${If} $0 != ""
    MessageBox MB_OK|MB_ICONSTOP "Akarui was installed with Windows Installer. Use the MSI to update it, or uninstall it in Settings > Apps before switching to Setup. Your progress will stay on this computer." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "DisplayVersion"
  ${VersionCompare} "$0" "${VERSION}" $1
  ${If} $1 == 1
    MessageBox MB_OK|MB_ICONSTOP "A newer version of Akarui is already installed." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro PrepareAccount
FunctionEnd

Section "Akarui"
  SetOutPath "$INSTDIR"
  File /r "Akarui\*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Akarui.lnk" "$INSTDIR\Akarui.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "Akarui"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "Akarui"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\Akarui.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  SectionGetSize 0 $0
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "EstimatedSize" $0
SectionEnd

Section "Uninstall"
  Delete "$SMPROGRAMS\Akarui.lnk"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  !include "RemoveFiles.nsh"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
