@echo off
rem Ricompila autumn_gpu.dll con MinGW-w64 (g++ nel PATH)
g++ -O2 -std=c++17 -shared present.cpp -o autumn_gpu.dll -ld3d11 -ldxgi -ldcomp -luser32 -static -static-libgcc -static-libstdc++ || exit /b 1
echo OK: autumn_gpu.dll
