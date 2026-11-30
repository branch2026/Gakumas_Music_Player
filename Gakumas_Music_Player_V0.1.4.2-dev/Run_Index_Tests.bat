@echo off
cd /d "%~dp0"
python -m unittest discover -s engine -p "test_*.py" -v
pause
