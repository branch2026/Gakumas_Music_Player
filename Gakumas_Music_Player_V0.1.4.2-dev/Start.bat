@echo off
cd /d "%~dp0"
if not exist "%~dp0app\GakumasMusicPlayer.exe" (
  call "%~dp0Build_and_Start.bat"
  exit /b
)
start "" "%~dp0app\GakumasMusicPlayer.exe"
