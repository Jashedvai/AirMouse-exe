@echo off
REM Build-AirMouseReceiver.bat - Copyright (c) 2026 Jashed
setlocal
set "CSC64=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "CSC32=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if exist "%CSC64%" (
    set "CSC=%CSC64%"
) else if exist "%CSC32%" (
    set "CSC=%CSC32%"
) else (
    echo Windows .NET Framework C# compiler was not found.
    pause
    exit /b 1
)

echo Compiling AirMouseReceiver.exe...
"%CSC%" /nologo /optimize /out:AirMouseReceiver.exe AirMouseReceiver.cs

if errorlevel 1 (
    echo Build failed.
    pause
    exit /b 1
)

echo Built AirMouseReceiver.exe successfully.
echo Starting AirMouseReceiver.exe...
AirMouseReceiver.exe
