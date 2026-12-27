# Roblob

<div align="center">

<img src="Bloxstrap/Bloxstrap.png" alt="Roblob Icon" width="128" height="128" />

**Roblob** is a feature-packed Roblox bootstrapper fork based on Fishstrap and Bloxstrap.

</div>

## Key Features

- **Dedicated GPU or CPU Rendering Selection:**
  - Directly choose whether Roblox runs on your **Dedicated GPU (High Performance)** or **CPU (Integrated Graphics / Power Saving)** right from settings.
  - Automatically updates the Windows DirectX Graphics performance preference (`UserGpuPreferences`) and launches Roblox with appropriate GPU/CPU environment and vendor shims.
  - Automatically detects and displays your system's installed GPUs in the settings menu.
- **Custom Shift Lock:**
  - Pick a style, color or your own image, resize it with a slider and preview it in the settings menu.
- **Enhanced Bootstrapper Features:**
  - Full FastFlag Editor and presets (Rendering mode, framerate cap, MSAA, etc.).
  - Global Basic Settings (GBS) editor.
  - Multi-instance support, Discord Rich Presence, custom cursors, sounds, and fonts.
  - Cleaner and automated cache management.

## GPU / CPU Selection

Under **Bootstrapper**. Roblob finds the graphics cards in your PC by itself:
- **Dedicated GPU (High Performance):** Forces Roblox to utilize your discrete graphics card (e.g. NVIDIA GeForce RTX / AMD Radeon RX) via Windows DirectX preferences (`GpuPreference=2;`) and high-performance vendor shims.
- **CPU (Integrated Graphics / Power Saving):** Directs Roblox to use power-saving processor graphics (e.g. Intel UHD / Iris Xe / AMD Radeon integrated graphics) via Windows DirectX preferences (`GpuPreference=1;`).
- **CPU (Software Rasterizer / WARP):** Forces Roblox to run entirely on the CPU using Microsoft's Direct3D 11 WARP (Windows Advanced Rasterization Platform) CPU software rasterizer, ideal for compatibility or CPUs without integrated GPUs.
- **System Default:** Restores default Windows graphics scheduling behavior.

## Building from Source

Requirements:
- .NET 6.0 SDK or .NET 8.0 SDK (with `net6.0-windows` workload)
- Windows 10/11

```powershell
dotnet build Roblob.sln
```

To make the single file people download (`release/RoblobInstaller.exe`):

```powershell
./Launcher/make.ps1
```
