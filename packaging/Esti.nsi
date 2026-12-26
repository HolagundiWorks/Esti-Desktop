Unicode true
; APPKEY, APPEXE and the program IDs keep the names from before the rename to ARTO and COBIT, so an update finds the
; installed copy and its file links. OLDNAME is the earlier Start menu name.
!ifdef BUILDER
  !define APPNAME "COBIT"
  !define OLDNAME "ESTI-Builder"
  !define APPKEY "HolagundiWorks.EstiBuilder"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef ZONING
  !define APPNAME "BYLO Calc"
  !define APPKEY "HolagundiWorks.Zoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef KARNATAKAZONING
  !define APPNAME "Karnataka General Zoning"
  !define APPKEY "HolagundiWorks.KarnatakaZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef BELAGAVIZONING
  !define APPNAME "Belagavi Zoning Calculator"
  !define APPKEY "HolagundiWorks.BelagaviZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef HUBBALLIZONING
  !define APPNAME "Hubballi-Dharwad Zoning Calculator"
  !define APPKEY "HolagundiWorks.HubballiZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef BBMPZONING
  !define APPNAME "BBMP Zoning Calculator"
  !define APPKEY "HolagundiWorks.BbmpZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef HAMPIZONING
  !define APPNAME "Hampi Zoning Calculator"
  !define APPKEY "HolagundiWorks.HampiZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef HOSPETZONING
  !define APPNAME "Hospet Zoning Regulations"
  !define APPKEY "HolagundiWorks.HospetZoning"
  !define APPEXE "Esti.WinUI.exe"
!else ifdef WINUI
  !define APPNAME "ARTO WinUI Beta"
  !define OLDNAME "ESTI WinUI Beta"
  !define APPKEY "ESTI.WinUI.Beta"
  !define APPEXE "Esti.WinUI.exe"
  !define PROJECTPROGID "ESTI.WinUI.Project"
  !define PROJECTDESCRIPTION "ARTO WinUI project"
!else
  !define APPNAME "ARTO"
  !define OLDNAME "ESTI"
  !define APPKEY "ESTI"
  !define APPEXE "Esti.Desktop.exe"
  !define PROJECTPROGID "ESTI.Project"
  !define PROJECTDESCRIPTION "ARTO project"
!endif
Name "${APPNAME}"
VIProductVersion "${FILEVERSION}"
VIAddVersionKey "ProductName" "${APPNAME}"
VIAddVersionKey "FileDescription" "${APPNAME} Windows installer"
VIAddVersionKey "FileVersion" "${APPVERSION}"
VIAddVersionKey "LegalCopyright" "Copyright ARTO contributors. Licensed under the Apache License 2.0."
OutFile "${SETUP}"
InstallDir "$LOCALAPPDATA\Programs\${APPNAME}"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "InstallLocation"
RequestExecutionLevel user
!ifdef ZONING
  Icon "..\assets\brand\icons\bylo-calc.ico"
  UninstallIcon "..\assets\brand\icons\bylo-calc.ico"
!else ifdef BUILDER
  Icon "..\assets\brand\icons\cobit.ico"
  UninstallIcon "..\assets\brand\icons\cobit.ico"
!else
  Icon "..\assets\brand\icons\arto.ico"
  UninstallIcon "..\assets\brand\icons\arto.ico"
!endif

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
    Abort "${APPNAME} requires Windows 10 or later."
  ${EndIf}
  ${IfNot} ${IsNativeAMD64}
    SetErrorLevel 2
    Abort "The ${APPNAME} installer requires a Windows x64 system."
  ${EndIf}
FunctionEnd

!ifdef WINUI
; ARTO Admin and ARTO Takeoff became part of ARTO. Their own uninstallers remove them and leave all company data.
!macro RemoveMergedApp KEY
  ReadRegStr $3 HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${KEY}" "InstallLocation"
  ${If} $3 != ""
  ${AndIf} ${FileExists} "$3\Uninstall.exe"
    ExecWait '"$3\Uninstall.exe" /S _?=$3'
    Delete "$3\Uninstall.exe"
    RMDir "$3"
  ${EndIf}
!macroend
!endif

Section "Install"
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File /r "${PAYLOAD}\*.*"
  ${If} ${Errors}
    SetErrorLevel 3
    Abort "Release files could not be installed. Close ${APPNAME} and run the installer again."
  ${EndIf}
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "/Smoke" $1
  ${If} ${Errors}
    CreateShortCut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\${APPEXE}"
    !ifdef OLDNAME
    IfFileExists "$SMPROGRAMS\${APPNAME}.lnk" 0 +2
    Delete "$SMPROGRAMS\${OLDNAME}.lnk"
    Delete "$INSTDIR\Assets\esti-dark.png"
    Delete "$INSTDIR\Assets\esti-light.png"
    !endif
    !ifdef WINUI
    !insertmacro RemoveMergedApp "HolagundiWorks.EstiAdmin"
    !insertmacro RemoveMergedApp "HolagundiWorks.EstiTakeoff"
    !endif
    !ifdef ZONING
    IfFileExists "$SMPROGRAMS\${APPNAME}.lnk" 0 +2
    Delete "$SMPROGRAMS\Zoning Calculators.lnk"
    !endif
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayName" "${APPNAME}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "Publisher" "Vishwabhiram D Holagundi"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayVersion" "${APPVERSION}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "DisplayIcon" "$INSTDIR\${APPEXE},0"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    !ifdef PROJECTPROGID
    WriteRegStr HKCU "Software\Classes\${PROJECTPROGID}" "" "${PROJECTDESCRIPTION}"
    WriteRegStr HKCU "Software\Classes\${PROJECTPROGID}\DefaultIcon" "" '"$INSTDIR\${APPEXE}",0'
    WriteRegStr HKCU "Software\Classes\${PROJECTPROGID}\shell\open\command" "" '"$INSTDIR\${APPEXE}" "%1"'
    WriteRegStr HKCU "Software\Classes\.esti\OpenWithProgids" "${PROJECTPROGID}" ""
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
  !ifdef PROJECTPROGID
  DeleteRegValue HKCU "Software\Classes\.esti\OpenWithProgids" "${PROJECTPROGID}"
  DeleteRegKey HKCU "Software\Classes\${PROJECTPROGID}"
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
