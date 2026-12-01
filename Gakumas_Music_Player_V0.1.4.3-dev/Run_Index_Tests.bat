@echo off
setlocal
cd /d "%~dp0"
call "%~dp0tools\PortableBuildEnv.bat"
if errorlevel 1 goto failed
python -B -m unittest discover -s engine -p "test_*.py" -v
if errorlevel 1 goto failed
python -B -m unittest discover -s tests -p "test_*.py" -v
if errorlevel 1 goto failed
pause
exit /b 0
:failed
echo Test or portable directory setup failed.
pause
exit /b 1
