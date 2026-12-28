; Compile the copy in the build folder created by prepare-installer.mjs.
Unicode true
RequestExecutionLevel user
ManifestSupportedOS all
ManifestDPIAware true
SetCompressor zlib
AllowSkipFiles off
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
!define MUI_WELCOMEPAGE_TEXT "Setup will install Akarui for your Windows account and add it to the Start menu.$\r$\n$\r$\nYour progress and settings will stay in place."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Akarui.exe"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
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
!macroend

; A failed write probe proves nothing about a running app. Check the owner of
; each Akarui window instead, including when 32-bit Setup runs on Arm64.
; A portable copy and unrelated windows with the same title must stay open.
!macro CheckAkaruiWindows
  scan:
    StrCpy $0 0
  nextWindow:
    FindWindow $0 "" "Akarui" 0 $0
    StrCmp $0 0 ready
    System::Call 'user32::IsWindowVisible(p r0) i .r1'
    StrCmp $1 0 nextWindow
    System::Call 'user32::GetWindowThreadProcessId(p r0, *i .r1) i .r2'
    StrCmp $2 0 nextWindow
    ; PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE
    System::Call 'kernel32::OpenProcess(i 0x101000, i 0, i r1) p .r2'
    StrCmp $2 0 nextWindow
    System::Call 'kernel32::QueryFullProcessImageNameW(p r2, i 0, w .r3, *i ${NSIS_MAX_STRLEN}) i .r4'
    StrCmp $4 0 unrelated
    StrCmp $3 "$INSTDIR\Akarui.exe" 0 unrelated

    MessageBox MB_OKCANCEL|MB_ICONQUESTION|MB_DEFBUTTON2 "Close the open Akarui window and continue?$\r$\n$\r$\nFinish any active exercise first. Cancel to leave Akarui open." /SD IDCANCEL IDCANCEL cancelled
    ; Recheck ownership after the prompt. Never force-terminate a process.
    System::Call 'user32::GetWindowThreadProcessId(p r0, *i .r3) i .r4'
    StrCmp $4 0 rescan
    StrCmp $1 $3 0 rescan
    System::Call 'user32::PostMessageW(p r0, i ${WM_CLOSE}, p 0, p 0)'
    System::Call 'kernel32::WaitForSingleObject(p r2, i 5000) i .r4'
    StrCmp $4 0 rescan
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Akarui (PID $1) has not closed. Close its windows, then choose Retry." /SD IDCANCEL IDCANCEL cancelled
  rescan:
    System::Call 'kernel32::CloseHandle(p r2)'
    Goto scan
  unrelated:
    System::Call 'kernel32::CloseHandle(p r2)'
    Goto nextWindow
  cancelled:
    System::Call 'kernel32::CloseHandle(p r2)'
    SetErrorLevel 32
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
  !insertmacro CheckAkaruiWindows
  SetOutPath "$INSTDIR"
  ; Write the launcher first. A real lock must fail before replacing the
  ; remaining files. NSIS handles read-only attributes and reports the path.
  File "Akarui\Akarui.exe"
  File /r /x Akarui.exe "Akarui\*"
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

; Use the actual delete operation, not a request for unrelated write access.
; Keep the uninstall entry and shortcut available if Windows refuses removal.
Function un.DeleteInstalledFile
  Pop $0
  retryDelete:
    ClearErrors
    Delete "$0"
    IfErrors 0 deleted
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Windows could not remove this file:$\r$\n$0$\r$\n$\r$\nCheck permissions and whether another program is using it, then choose Retry." /SD IDCANCEL IDRETRY retryDelete
    SetErrorLevel 1
    Abort
  deleted:
FunctionEnd

Section "Uninstall"
  !insertmacro CheckAkaruiWindows
  Push "$INSTDIR\Akarui.exe"
  Call un.DeleteInstalledFile
  !include "RemoveFiles.nsh"
  Delete "$SMPROGRAMS\Akarui.lnk"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
