@echo off
setlocal
cd /d "%~dp0"
if not exist "Build\KaramaniReborn.exe" (
  echo Once Windows surumunu derleyin: Tools\unity_batch.ps1 -Job Build
  pause
  exit /b 1
)
"Build\KaramaniReborn.exe" --karamani-almos-art
endlocal
