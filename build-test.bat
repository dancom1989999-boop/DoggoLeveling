@echo off
rem TEST build: everything other players can do is on, without switches. Only for you and friends who know. Do not release it.
setlocal
cd /d "%~dp0"
if "%AoQGameDir%"=="" set "AoQGameDir=%USERPROFILE%\Desktop\AoQ_PCVR_v0_5_0f\AoQ_PCVR_v0_5_0f\"
if not exist "%AoQGameDir%AttackOnQuest_Data\Managed\Assembly-CSharp.dll" (
  echo Game not found in "%AoQGameDir%". Change the path near the top of build.bat.
  echo GAME NOT FOUND: "%AoQGameDir%" > build-log.txt
  pause
  exit /b 1
)
rem The version number from DoggoLeveling.csproj, for the name of the folder and the zip.
set "VER="
for /f "tokens=3 delims=<>" %%v in ('findstr /c:"<Version>" DoggoLeveling.csproj') do set "VER=%%v"
if "%VER%"=="" set "VER=test"
if not exist TEST mkdir TEST
dotnet build DoggoLeveling.csproj -c Release -nologo --no-incremental -p:DoggoTest=true > build-log.txt 2>&1
if errorlevel 1 (
  findstr /c:"error" build-log.txt
  echo.
  echo BUILD FAILED. Tell Claude, the details are in build-log.txt.
  pause
  exit /b 1
)
if not exist "TEST\DoggoLeveling-%VER%" mkdir "TEST\DoggoLeveling-%VER%"
copy /y bin\Release\DoggoLeveling.dll "TEST\DoggoLeveling-%VER%\" >nul
del bin\Release\DoggoLeveling.dll
if exist "TEST\DoggoLeveling-%VER%.zip" del "TEST\DoggoLeveling-%VER%.zip"
rem tar makes a zip that opens everywhere. Very old Windows has no tar: then PowerShell makes it.
tar -a -c -f "TEST\DoggoLeveling-%VER%.zip" -C TEST "DoggoLeveling-%VER%" >> build-log.txt 2>&1
if not exist "TEST\DoggoLeveling-%VER%.zip" powershell -NoProfile -Command "Compress-Archive -Path 'TEST\DoggoLeveling-%VER%' -DestinationPath 'TEST\DoggoLeveling-%VER%.zip' -Force" >> build-log.txt 2>&1
echo TEST BUILD OK: version %VER%.
echo The mod is in TEST\DoggoLeveling-%VER% and zipped as TEST\DoggoLeveling-%VER%.zip. Do not release this one.
pause
