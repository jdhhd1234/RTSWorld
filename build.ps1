# Usage:
#   .\build.ps1             C++ and C# debug build for the Windows editor
#   .\build.ps1 -Release    Same with release settings
param([switch]$Release)
$ErrorActionPreference = 'Stop'
$GodotCppVersion = '10.0.1-stable'
$root = $PSScriptRoot

# Windows PowerShell 5.1 turns a native program's stderr output into an error
# record, and 'Stop' then aborts the script even when the program succeeded
# (git progress, linker notes). Run native commands with 'Continue' and judge
# them by exit code only.
function Invoke-Native {
    param(
        [Parameter(Mandatory)][scriptblock]$Command,
        [Parameter(Mandatory)][string]$FailMessage
    )
    $ErrorActionPreference = 'Continue'
    & $Command 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE) { throw "$FailMessage (exit code $LASTEXITCODE)" }
}

# The editor loads the C# "Debug" build; "ExportRelease" is what exports use.
if ($Release) { $mode = 'release'; $configuration = 'ExportRelease' }
else { $mode = 'debug'; $configuration = 'Debug' }

if (-not (Test-Path "$root\native\godot-cpp\SConstruct")) {
    Invoke-Native -FailMessage 'godot-cpp clone failed' {
        git clone --depth 1 --branch $GodotCppVersion https://github.com/godotengine/godot-cpp "$root\native\godot-cpp"
    }
}

Invoke-Native -FailMessage 'C++ build failed' {
    python -m SCons -C "$root\native" "platform=windows" "target=template_$mode" "compiledb=yes" "-j$env:NUMBER_OF_PROCESSORS"
}

Invoke-Native -FailMessage 'C# build failed' {
    dotnet build "$root\RTSWorld.csproj" -c $configuration
}
