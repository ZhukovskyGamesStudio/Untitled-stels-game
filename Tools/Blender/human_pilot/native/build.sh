#!/usr/bin/env bash
# Compiles cloth.cpp to cloth.dll beside it (Visual Studio's C++ compiler). Run once, and after changing it.
cd "$(dirname "$0")" || exit 1
vs=$(ls -d "/c/Program Files/Microsoft Visual Studio/"*/*/VC/Auxiliary/Build/vcvars64.bat | tail -1)
[ -n "$vs" ] || { echo "no Visual Studio with C++ found"; exit 1; }
printf '@call "%s" >nul\r\ncl /nologo /O2 /fp:fast /arch:AVX2 /EHsc /LD cloth.cpp /Fe:cloth.dll\r\n' "$(cygpath -w "$vs")" > build.tmp.bat
cmd //c ".\\build.tmp.bat"; code=$?
rm -f build.tmp.bat cloth.obj cloth.lib cloth.exp
exit $code
