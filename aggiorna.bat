@echo off
setlocal
cd /d "%~dp0"
echo Aggiornamento Autumn da github.com/An5675/autumn ...
if exist ".git" (
  where git >nul 2>nul && (
    git pull --ff-only || goto :fail
    goto :build
  )
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $root=(Get-Location).Path; $u='https://codeload.github.com/An5675/autumn/zip/refs/heads/main'; $z=Join-Path $env:TEMP 'autumn-main.zip'; $d=Join-Path $env:TEMP 'autumn-upd'; Invoke-WebRequest -UseBasicParsing -Uri $u -OutFile $z; if (Test-Path $d) { Remove-Item -Recurse -Force $d }; Expand-Archive -Force $z $d; $src=Join-Path $d 'autumn-main'; Copy-Item -Force (Join-Path $src 'src\*') (Join-Path $root 'src'); foreach ($f in 'README.md','present.cpp','build_dll.bat','aggiorna.bat') { $p=Join-Path $src $f; if (Test-Path $p) { Copy-Item -Force $p $root } }" || goto :fail
:build
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 || goto :fail
echo.
echo Fatto: Autumn.exe aggiornato all'ultima versione.
echo Chiudi Autumn e riavvialo.
pause
exit /b 0
:fail
echo.
echo ERRORE durante l'aggiornamento o la compilazione.
pause
exit /b 1
