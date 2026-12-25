@echo off
chcp 65001 >nul
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" echo Windows derleyicisi bulunamadi: %CSC% & pause & exit /b 1
if not exist cikti mkdir cikti
taskkill /f /im OrangeMonitor.exe >nul 2>&1
if exist cikti\OrangeMonitor.exe del /q cikti\OrangeMonitor.exe >nul 2>&1
if exist cikti\OrangeMonitor.exe echo Orange Monitor acik. Menu - Cikis ile kapatip tekrar dene. & pause & exit /b 1
copy /y lib\*.dll cikti >nul
"%CSC%" /nologo /codepage:65001 /utf8output /target:winexe /platform:x64 /optimize+ /win32icon:orange.ico /win32manifest:app.manifest /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:lib\LibreHardwareMonitorLib.dll /out:cikti\OrangeMonitor.exe *.cs
if errorlevel 1 echo. & echo HATA: yukaridaki satirlara bak. & pause & exit /b 1
echo Tamam: cikti\OrangeMonitor.exe
set NSIS=%ProgramFiles(x86)%\NSIS\makensis.exe
if exist "%NSIS%" goto kurulum
echo Setup icin NSIS gerekli: https://nsis.sourceforge.io  (programi denemek icin gerekmez)
goto son
:kurulum
"%NSIS%" /V2 setup.nsi
if errorlevel 1 echo HATA: Setup olusturulamadi. & pause & exit /b 1
echo Tamam: OrangeMonitor-Setup.exe
:son
pause
