@echo off
rem Starts the 2D Tiny Garden prototype. The 3D game still starts with Play.cmd.
setlocal
cd /d "%~dp0"
set "MORI_ENGINE=.tools\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64.exe"
if not exist "%MORI_ENGINE%" (
    echo Run Play.cmd once first: it downloads Godot 4.5.1 .NET into .tools.
    pause
    exit /b 1
)
dotnet build Mori.csproj --nologo
if errorlevel 1 goto failure
start "Mori Tiny Garden" "%MORI_ENGINE%" --path "%~dp0." res://TinyGarden/TinyGarden.tscn
exit /b 0
:failure
echo Tiny Garden could not start. The error is shown above.
pause
exit /b 1
