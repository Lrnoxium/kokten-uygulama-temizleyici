#!/bin/sh
# Linux'ta derleme: mono-mcs ve binutils-mingw-w64 gerekir. Windows'ta derle.bat kullan.
set -e
cd "$(dirname "$0")"; mkdir -p out
x86_64-w64-mingw32-windres --preprocessor=gcc --preprocessor-arg=-E --preprocessor-arg=-xc-header --preprocessor-arg=-DRC_INVOKED -I res -c 65001 res/kokten.rc -O res -o out/kokten.res
R="-r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Core.dll"
mcs -langversion:5 -sdk:4.8-api -nologo -codepage:utf8 -platform:x64 -optimize+ -target:winexe -win32res:out/kokten.res $R -out:out/Kokten.exe src/*.cs
