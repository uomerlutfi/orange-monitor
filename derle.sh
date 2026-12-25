#!/bin/bash
# Orange Monitor derleme (Linux / WSL, Ubuntu). Windows'ta derle.bat kullan.
# Gerekli: sudo apt install dotnet-sdk-8.0 mono-devel nsis
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p cikti
cp lib/*.dll cikti/
A=/usr/lib/mono/4.7.2-api
CSC=$(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | tail -1 || true)
[ -n "$CSC" ] || { echo "dotnet SDK bulunamadı"; exit 1; }
dotnet "$CSC" -nologo -noconfig -nostdlib+ -langversion:5 -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Drawing.dll -r:$A/System.Windows.Forms.dll \
  -r:lib/LibreHardwareMonitorLib.dll -target:winexe -platform:x64 -optimize+ -utf8output -win32icon:orange.ico -win32manifest:app.manifest -out:cikti/OrangeMonitor.exe ./*.cs
makensis -V2 setup.nsi
echo "Hazır: OrangeMonitor-Setup.exe"
