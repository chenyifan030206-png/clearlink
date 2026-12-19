#!/bin/bash
set -eu
mkdir -p dist
x86_64-w64-mingw32-windres -I apps/android/src/main/res/raw apps/windows/sample.rc -O coff -o dist/sample.o
x86_64-w64-mingw32-g++ -std=c++20 -Icore -Icore/include -Os -s -static -mwindows apps/windows/main.cpp core/policy.cpp core/src/session/owner.cpp dist/sample.o -o dist/ClearLink.exe -lmfplay -lmfplat -lmfuuid -lole32 -lshlwapi -luuid
