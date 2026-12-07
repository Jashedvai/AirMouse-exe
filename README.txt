AirMouse Windows Receiver Kit
Copyright (c) 2026 Jashed. All rights reserved.

Quick Start (No External SDK Required):
1. Extract all files into a folder on your Windows 10 or 11 PC.
2. Double-click Build-AirMouseReceiver.bat.
   This uses the built-in Windows C# compiler (csc.exe) to produce
   AirMouseReceiver.exe in one second and starts the WebSocket server
   on port 8765.
3. Allow local network access when Windows Firewall prompts.
4. Connect from the AirMouse Android app or AirMouse Studio web console
   using ws://169.254.8.1:8765/ws or pair PIN 607827.

Optional Rust Build:
Run build_exe.ps1 with Rust installed to compile the Rust binary inside rust/.
