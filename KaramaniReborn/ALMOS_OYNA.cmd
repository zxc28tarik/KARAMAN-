@echo off
setlocal
cd /d "%~dp0"
if not exist "Build\KaramaniReborn.exe" (
  echo Once Windows surumunu derleyin.
  pause
  exit /b 1
)
"Build\KaramaniReborn.exe" --karamani-almos-chapter
endlocal
