# build_exe.ps1 - Copyright (c) 2026 Jashed
$ErrorActionPreference = "Stop"

if (Get-Command cargo -ErrorAction SilentlyContinue) {
    Write-Host "Building Rust release binary..."
    Push-Location rust
    cargo build --release --target x86_64-pc-windows-msvc
    Copy-Item "target\x86_64-pc-windows-msvc\release\airmouse-receiver.exe" "..\AirMouseReceiver.exe" -Force
    Pop-Location
    Write-Host "Created AirMouseReceiver.exe via Cargo."
} else {
    Write-Host "Cargo not found. Compiling standalone .NET C# binary..."
    & "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /out:AirMouseReceiver.exe AirMouseReceiver.cs
    Write-Host "Created AirMouseReceiver.exe via csc.exe."
}
