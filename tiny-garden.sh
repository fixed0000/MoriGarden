#!/bin/sh
# Starts the 2D Tiny Garden prototype on macOS or Linux.
# Needs Godot 4.5.1 .NET on PATH as "godot" (or set GODOT=/path/to/Godot) and the .NET 8 SDK.
set -e
cd "$(dirname "$0")"
dotnet build Mori.csproj --nologo
"${GODOT:-godot}" --path . res://TinyGarden/TinyGarden.tscn
