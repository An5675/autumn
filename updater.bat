@echo off
setlocal
cd /d "%~dp0"
echo Updating Autumn from github.com/An5675/autumn ...
tasklist /FI "IMAGENAME eq Autumn.exe" 2>nul | find /I "Autumn.exe" >nul
if not errorlevel 1 (
  echo.
  echo Autumn is running: close it first ^(tray leaf -^> Let autumn end^), then run this again.
  pause
  exit /b 1
)
if exist ".git" (
  where git >nul 2>nul && (
    git pull --ff-only || goto :fail
    goto :build
  )
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $root=(Get-Location).Path; $u='https://codeload.github.com/An5675/autumn/zip/refs/heads/main'; $z=Join-Path $env:TEMP 'autumn-main.zip'; $d=Join-Path $env:TEMP 'autumn-upd'; Invoke-WebRequest -UseBasicParsing -Uri $u -OutFile $z; if (Test-Path $d) { Remove-Item -Recurse -Force $d }; Expand-Archive -Force $z $d; $src=Join-Path $d 'autumn-main'; $sd=Join-Path $root 'src'; if (-not (Test-Path $sd)) { New-Item -ItemType Directory -Force $sd | Out-Null }; Copy-Item -Force (Join-Path $src 'src\*') $sd; foreach ($f in 'README.md','present.cpp','build_dll.bat','updater.bat','LICENSE','build.ps1','autumn_gpu.dll') { $p=Join-Path $src $f; if (Test-Path $p) { Copy-Item -Force $p $root } }" || goto :fail
:build
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 || goto :fail
rem Build ok: in a non-git folder keep only what is needed to run (exe, dll, README, LICENSE, this script).
if not exist ".git" (
  if exist "src" rmdir /s /q "src"
  if exist "build.ps1" del /q "build.ps1"
  if exist "present.cpp" del /q "present.cpp"
  if exist "build_dll.bat" del /q "build_dll.bat"
)
echo.
echo Done: Autumn.exe updated to the latest version.
echo Close Autumn and start it again.
pause
exit /b 0
:fail
echo.
echo ERROR while updating or building.
pause
exit /b 1
