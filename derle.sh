#!/bin/bash
# Orange Monitor derleme (Linux / WSL, Ubuntu).
# Gerekli: sudo apt install dotnet-sdk-8.0 mono-devel nsis curl unzip
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p indir cikti
SURUM=v0.9.6
LHM=https://github.com/LibreHardwareMonitor/LibreHardwareMonitor
RAW=https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/$SURUM
[ -f indir/lhm.zip ] || curl -fL -o indir/lhm.zip $LHM/releases/download/$SURUM/LibreHardwareMonitor.zip
if [ ! -f indir/PawnIO_setup.exe ]; then
  curl -fL -o indir/PawnIO_setup.exe $RAW/LibreHardwareMonitor.Windows.Forms/Resources/PawnIO_setup.exe ||
  curl -fL -o indir/PawnIO_setup.exe $RAW/LibreHardwareMonitor/Resources/PawnIO_setup.exe
fi
sha256sum -c - <<SON
086d9f1b5a99e643edc2cfaaac16051685b551e4c5ac0b32a57c58c0e529c001  indir/lhm.zip
a3a46226c5e2824f4cdd42be0eecbabfc672c86f7889710f5ab1e6ad385b47a0  indir/PawnIO_setup.exe
SON
for d in LibreHardwareMonitorLib System.Memory RAMSPDToolkit-NDD HidSharp DiskInfoToolkit System.Runtime.CompilerServices.Unsafe BlackSharp.Core System.Numerics.Vectors System.Buffers; do
  unzip -ojq indir/lhm.zip "$d.dll" -d cikti
done
A=/usr/lib/mono/4.7.2-api
CSC=$(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll /usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | tail -1 || true)
[ -n "$CSC" ] || { echo "dotnet SDK bulunamadı"; exit 1; }
dotnet "$CSC" -nologo -noconfig -nostdlib+ -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Drawing.dll -r:$A/System.Windows.Forms.dll \
  -r:cikti/LibreHardwareMonitorLib.dll -target:winexe -platform:x64 -optimize+ -utf8output -win32icon:orange.ico -win32manifest:app.manifest -out:cikti/OrangeMonitor.exe ./*.cs
makensis -V2 setup.nsi
echo "Hazır: OrangeMonitor-Setup.exe"
