@echo off
rem Builds the current game with the project's own checks, then starts it. Close the Unity Editor first.
cd /d "%~dp0.."
for %%A in (Compile EditMode PlayMode Build) do (
  echo.
  echo ===== %%A =====
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\unity-check.ps1 -Action %%A
  if errorlevel 1 goto failed
)
start "" "builds\windows\LivingNationPrototype.exe"
echo.
echo Finished. The game is starting.
pause
exit /b 0
:failed
echo.
echo A check failed. Tell Claude: the results are in artifacts\unity
pause
exit /b 1
