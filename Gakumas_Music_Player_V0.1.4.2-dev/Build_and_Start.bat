@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 goto missing
for /f "delims=" %%i in ('dotnet --list-sdks 2^>nul') do set "HAS_SDK=1"
if not defined HAS_SDK goto missing
set "NUGET_PACKAGES=%~dp0.nuget\packages"
set "NUGET_HTTP_CACHE_PATH=%~dp0.nuget\http-cache"
set "NUGET_PLUGINS_CACHE_PATH=%~dp0.nuget\plugins-cache"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
dotnet restore "src\SCSPMusicPlayer.csproj" -r win-x64 --configfile "%~dp0NuGet.Config"
if errorlevel 1 goto failed
dotnet publish "src\SCSPMusicPlayer.csproj" -c Release -r win-x64 --self-contained false --no-restore -o "%~dp0app"
if errorlevel 1 goto failed
if not exist "%~dp0app\GakumasMusicPlayer.exe" goto failed
start "" "%~dp0app\GakumasMusicPlayer.exe"
exit /b 0
:missing
echo Install .NET SDK x64 (9 or compatible newer SDK), not just Runtime.
echo https://dotnet.microsoft.com/download/dotnet/9.0
pause
exit /b 1
:failed
echo Build failed. No EXE will be launched. Send the full console output.
pause
exit /b 1
