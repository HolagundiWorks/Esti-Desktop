Unicode true
!ifdef WINUI
  !define APPNAME "ESTI WinUI Beta"
  !define APPKEY "ESTI.WinUI.Beta"
  !define APPEXE "Esti.WinUI.exe"
!else
  !define APPNAME "ESTI"
  !define APPKEY "ESTI"
  !define APPEXE "Esti.Desktop.exe"
!endif
Name "${APPNAME}"
VIProductVersion "${FILEVERSION}"
VIAddVersionKey "ProductName" "ESTI"
VIAddVersionKey "FileDescription" "ESTI Windows installer"
VIAddVersionKey "FileVersion" "${APPVERSION}"
OutFile "${SETUP}"
InstallDir "$LOCALAPPDATA\Programs\${APPNAME}"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "InstallLocation"
RequestExecutionLevel user
Icon "..\ESTi-brand-kit\icons\esti-blue.ico"
UninstallIcon "..\ESTi-brand-kit\icons\esti-blue.ico"

!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

Page directory
Page instfiles
UninstPage instfiles

Function .onInit
  ${IfNot} ${AtLeastWin10}
    SetErrorLevel 2
    Abort "ESTI requires Windows 10 or later."
  ${EndIf}
  ${IfNot} ${IsNativeAMD64}
    SetErrorLevel 2
    Abort "This ESTI installer requires a Windows x64 system."
  ${EndIf}
FunctionEnd

Section "Install"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File /r "${PAYLOAD}\*.*"
  ${If} ${Errors}
    SetErrorLevel 3
    Abort "Release files could not be installed. Close ESTI and run the installer again."
  ${EndIf}
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/Smoke" $1
  ${If} ${Errors}
    CreateShortCut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\${APPEXE}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayName" "${APPNAME}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayVersion" "${APPVERSION}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayIcon" "$INSTDIR\${APPEXE},0"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    !ifndef WINUI
    WriteRegStr HKCU "Software\Classes\ESTI.Project" "" "ESTI project"
    WriteRegStr HKCU "Software\Classes\ESTI.Project\DefaultIcon" "" '"$INSTDIR\${APPEXE}",0'
    WriteRegStr HKCU "Software\Classes\ESTI.Project\shell\open\command" "" '"$INSTDIR\${APPEXE}" "%1"'
    WriteRegStr HKCU "Software\Classes\.esti\OpenWithProgids" "ESTI.Project" ""
    System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
    !endif
  ${Else}
    FileOpen $2 "$INSTDIR\esti-smoke.flag" w
    FileClose $2
  ${EndIf}
SectionEnd

Section "Uninstall"
  IfFileExists "$INSTDIR\esti-smoke.flag" smoke
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}"
  !ifndef WINUI
  DeleteRegValue HKCU "Software\Classes\.esti\OpenWithProgids" "ESTI.Project"
  DeleteRegKey HKCU "Software\Classes\ESTI.Project"
  System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
  !endif
  Goto files
 smoke:
  Delete "$INSTDIR\esti-smoke.flag"
 files:
  !include "${FILES}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
