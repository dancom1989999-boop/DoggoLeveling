@echo off
rem Builds DoggoLeveling only, and packs a zip you can share. It does not touch the game folder or Doggo Extras.
setlocal
cd /d "%~dp0"
if "%AoQGameDir%"=="" set "AoQGameDir=%USERPROFILE%\Desktop\AoQ_PCVR_v0_5_0f\AoQ_PCVR_v0_5_0f\"
if not exist "%AoQGameDir%AttackOnQuest_Data\Managed\Assembly-CSharp.dll" (
  echo Game not found in "%AoQGameDir%". Change the path near the top of build.bat.
  echo GAME NOT FOUND: "%AoQGameDir%" > build-log.txt
  pause
  exit /b 1
)
if not exist READY mkdir READY
if exist READY\DoggoLeveling.dll del READY\DoggoLeveling.dll
if exist READY\DoggoLeveling-1.25.0.zip del READY\DoggoLeveling-1.25.0.zip
dotnet build DoggoLeveling.csproj -c Release -nologo --no-incremental > build-log.txt 2>&1
if errorlevel 1 (
  findstr /c:"error" build-log.txt
  echo.
  echo BUILD FAILED. Tell Claude, the details are in build-log.txt.
  pause
  exit /b 1
)
copy /y bin\Release\DoggoLeveling.dll READY\ >nul
if not exist obj\zip\BepInEx\plugins\DoggoLeveling mkdir obj\zip\BepInEx\plugins\DoggoLeveling
copy /y bin\Release\DoggoLeveling.dll obj\zip\BepInEx\plugins\DoggoLeveling\ >nul
copy /y README.md obj\zip\BepInEx\plugins\DoggoLeveling\ >nul
powershell -NoProfile -Command "Compress-Archive -Path 'obj\zip\BepInEx' -DestinationPath 'READY\DoggoLeveling-1.25.0.zip' -Force" >> build-log.txt 2>&1
if not exist READY\DoggoLeveling-1.25.0.zip echo The zip could not be made, but the DLL is fine.
echo BUILD OK. Look in the READY folder.
pause
