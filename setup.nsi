Unicode True
!include MUI2.nsh
!include x64.nsh
!define AD "Orange Monitor"
!define KAYIT "Software\Microsoft\Windows\CurrentVersion\Uninstall\OrangeMonitor"
Name "${AD}"
OutFile "OrangeMonitor-Setup.exe"
InstallDir "$PROGRAMFILES64\Orange Monitor"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
ManifestDPIAware true
VIProductVersion 1.5.4.0
VIAddVersionKey /LANG=1055 ProductName "${AD}"
VIAddVersionKey /LANG=1055 CompanyName "Orange Yazılım"
VIAddVersionKey /LANG=1055 FileDescription "${AD} Kurulum"
VIAddVersionKey /LANG=1055 FileVersion "1.5.4.0"
VIAddVersionKey /LANG=1055 LegalCopyright "Orange Yazılım"
!define MUI_ICON orange.ico
!define MUI_UNICON orange.ico
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_SMALLDESC
!define MUI_FINISHPAGE_RUN "$INSTDIR\OrangeMonitor.exe"
!define MUI_FINISHPAGE_RUN_TEXT "${AD}'ü şimdi aç"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE Turkish

Section "Orange Monitor" S1
  SectionIn RO
  nsExec::Exec 'taskkill /F /IM OrangeMonitor.exe'
  Pop $0
  Sleep 500
  SetOutPath "$INSTDIR"
  File lib\*.dll
  File cikti\OrangeMonitor.exe
  File LISANSLAR.txt
  File /oname=MPL-2.0.txt MPL-2.0.txt
  WriteUninstaller "$INSTDIR\Kaldir.exe"
  SetShellVarContext all
  CreateShortcut "$SMPROGRAMS\Orange Monitor.lnk" "$INSTDIR\OrangeMonitor.exe"
  CreateShortcut "$DESKTOP\Orange Monitor.lnk" "$INSTDIR\OrangeMonitor.exe"
  SetRegView 64
  WriteRegStr HKLM "${KAYIT}" DisplayName "${AD}"
  WriteRegStr HKLM "${KAYIT}" DisplayVersion "1.5.4"
  WriteRegStr HKLM "${KAYIT}" Publisher "Orange Yazılım"
  WriteRegStr HKLM "${KAYIT}" DisplayIcon "$INSTDIR\OrangeMonitor.exe"
  WriteRegStr HKLM "${KAYIT}" UninstallString '"$INSTDIR\Kaldir.exe"'
  WriteRegDWORD HKLM "${KAYIT}" NoModify 1
  WriteRegDWORD HKLM "${KAYIT}" NoRepair 1
SectionEnd

Section "PawnIO sensör sürücüsü" S2
  SetRegView 64
  ReadRegStr $0 HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO" DisplayVersion
  StrCpy $1 $0 1
  ${If} $0 == ""
  ${OrIf} $1 < 2
    InitPluginsDir
    SetOutPath "$PLUGINSDIR"
    File lib\PawnIO_setup.exe
    DetailPrint "PawnIO sürücüsü kuruluyor..."
    ExecWait '"$PLUGINSDIR\PawnIO_setup.exe" -install' $2
    SetOutPath "$INSTDIR"
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${S1} "Programın kendisi."
  !insertmacro MUI_DESCRIPTION_TEXT ${S2} "CPU ve anakart sıcaklığını okumak için gerekli açık kaynak sürücü. İşaretli bırak."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Orange Monitor yalnızca 64 bit Windows'ta çalışır."
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" Release
  ${If} $0 < 461808
    MessageBox MB_ICONSTOP "Orange Monitor için .NET Framework 4.7.2 veya üstü gerekli. Windows Update'i çalıştırıp tekrar dene." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

Section Uninstall
  nsExec::Exec 'schtasks /delete /tn "Orange Monitor" /f'
  Pop $0
  nsExec::Exec 'taskkill /F /IM OrangeMonitor.exe'
  Pop $0
  Sleep 500
  Delete "$INSTDIR\*.dll"
  Delete "$INSTDIR\OrangeMonitor.exe"
  Delete "$INSTDIR\LISANSLAR.txt"
  Delete "$INSTDIR\MPL-2.0.txt"
  Delete "$INSTDIR\Kaldir.exe"
  RMDir "$INSTDIR"
  SetShellVarContext all
  Delete "$SMPROGRAMS\Orange Monitor.lnk"
  Delete "$DESKTOP\Orange Monitor.lnk"
  SetRegView 64
  DeleteRegKey HKLM "${KAYIT}"
SectionEnd
