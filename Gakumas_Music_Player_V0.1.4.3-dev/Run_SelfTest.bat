@echo off
setlocal
cd /d "%~dp0"
call "%~dp0tools\PortableBuildEnv.bat"
if errorlevel 1 goto failed
dotnet run --project "tests\LibraryTest.csproj" -- "%~dp0tests\fixtures\library"
if errorlevel 1 goto failed
pause
exit /b 0
:failed
echo Self-test or portable directory setup failed.
pause
exit /b 1
