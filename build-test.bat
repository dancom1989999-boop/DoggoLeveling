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
if not exist TEST mkdir TEST
if exist TEST\DoggoLeveling.dll del TEST\DoggoLeveling.dll
dotnet build DoggoLeveling.csproj -c Release -nologo --no-incremental -p:DoggoTest=true > build-log.txt 2>&1
if errorlevel 1 (
  findstr /c:"error" build-log.txt
  echo.
  echo BUILD FAILED. Tell Claude, the details are in build-log.txt.
  pause
  exit /b 1
)
copy /y bin\Release\DoggoLeveling.dll TEST\ >nul
del bin\Release\DoggoLeveling.dll
echo TEST BUILD OK. Look in the TEST folder. Do not release this one.
pause
