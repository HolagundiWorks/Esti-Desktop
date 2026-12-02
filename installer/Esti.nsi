Unicode true
Name "ESTI"
OutFile "${SETUP}"
InstallDir "$LOCALAPPDATA\Programs\ESTI"
RequestExecutionLevel user
Icon "..\ESTi-brand-kit\icons\esti-blue.ico"
UninstallIcon "..\ESTi-brand-kit\icons\esti-blue.ico"

!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "WinVer.nsh"

Page directory
Page instfiles
UninstPage instfiles

Function .onInit
  ${IfNot} ${AtLeastWin10}
    Abort "ESTI requires Windows 10 or later."
  ${EndIf}
FunctionEnd

Section "Install"
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/Smoke" $1
  ${If} ${Errors}
    CreateShortCut "$SMPROGRAMS\ESTI.lnk" "$INSTDIR\Esti.Desktop.exe"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ESTI" "DisplayName" "ESTI"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ESTI" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  ${Else}
    FileOpen $2 "$INSTDIR\esti-smoke.flag" w
    FileClose $2
  ${EndIf}
SectionEnd

Section "Uninstall"
  IfFileExists "$INSTDIR\esti-smoke.flag" smoke
  Delete "$SMPROGRAMS\ESTI.lnk"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\ESTI"
  Goto files
 smoke:
  Delete "$INSTDIR\esti-smoke.flag"
 files:
  !include "${FILES}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
