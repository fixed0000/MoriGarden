@echo off
setlocal
cd /d "%~dp0"
rem Chao Editor only (the game is started separately with Play.cmd).
rem It edits the save in MORI_SAVE_DIRECTORY when that is set, otherwise the personal garden.
where pythonw >nul 2>&1
if not errorlevel 1 (
    start "" pythonw "%~dp0Tools\chao_editor.py"
    exit /b 0
)
where pyw >nul 2>&1
if not errorlevel 1 (
    start "" pyw -3 "%~dp0Tools\chao_editor.py"
    exit /b 0
)
echo The Chao Editor needs Python 3 with Tk. Install it from python.org, then double-click ChaoEditor.cmd again.
start "" "https://www.python.org/downloads/windows/"
pause
exit /b 1
