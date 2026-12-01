@echo off
rem Called after setlocal. Only the current shell and descendants are affected.
for %%I in ("%~dp0..") do set "PORTABLE_ROOT=%%~fI\"
set "DOTNET_CLI_HOME=%PORTABLE_ROOT%.dotnet"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
set "NUGET_PACKAGES=%PORTABLE_ROOT%.nuget\packages"
set "NUGET_HTTP_CACHE_PATH=%PORTABLE_ROOT%.nuget\http-cache"
set "NUGET_PLUGINS_CACHE_PATH=%PORTABLE_ROOT%.nuget\plugins-cache"
set "NUGET_SCRATCH=%PORTABLE_ROOT%.nuget\scratch"
set "TEMP=%PORTABLE_ROOT%cache\build-temp"
set "TMP=%TEMP%"
set "TMPDIR=%TEMP%"
set "PYTHONDONTWRITEBYTECODE=1"
if not exist "%TEMP%\." mkdir "%TEMP%"
if not exist "%TEMP%\." exit /b 1
exit /b 0
