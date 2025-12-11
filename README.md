# SmoothScrollX

A lightweight Windows background utility for system-wide smooth scrolling.

## Features
- Low-level mouse hook to intercept scroll events.
- Smooth animation with eased scrolling.
- Application exclusion list (prevents interference with games/IDEs).
- System tray control.

## Build Instructions
1.  Ensure you have .NET 8.0 SDK installed.
2.  Open the solution or folder in terminal.
3.  Run:
    ```powershell
    dotnet build -c Release
    ```
4.  The executable will be in `bin/Release/net8.0-windows/SmoothScrollX.exe`.

## Usage
- Run `SmoothScrollX.exe`.
- A blue icon will appear in the system tray.
- Left-click icon to toggle ON/OFF.
- Right-click for menu:
    - **Exclude [App]**: Quickly add current foreground app to exclusions.
    - **Edit Exclusions**: Open `exclusions.json` directly.
    - **Exit**: Quit the application.

## Exclusions
Edit `exclusions.json` to add process names (without .exe) that should trigger normal scrolling.
Default exclusions include `cmd`, `powershell`, `Code`, etc.
