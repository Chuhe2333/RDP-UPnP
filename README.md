<div align="center">

<img src="assets/icon.png" alt="RDP-UPnP" width="128" />

# RDP-UPnP

**A lightweight UPnP port forwarding & auto keep-alive utility for Windows Remote Desktop (RDP, TCP+UDP 3389)**

English | [简体中文](README.zh-CN.md)

</div>

---

## Why This Tool?

- **Bypass Clash / Mihomo / VPN Routing Interference**: Windows' built-in `HNetCfg.NATUPnP` often sends SSDP discovery packets through virtual adapters when TUN mode is enabled, causing gateway discovery to fail. RDP-UPnP binds directly to the selected physical NIC's IP address for SSDP multicast and forces SOAP requests to bypass the system proxy and connect directly to the gateway.
- **Auto-Recovery on UPnP Lease Expiry & Router Reboots**: Requests a permanent lease (`0s`) first and automatically falls back to a finite lease (`3600s`) if the router does not support it. A built-in periodic keep-alive monitor detects expired mappings, approaching lease expiration, or lost rules after a modem/router reboot, then automatically rediscovers the gateway and restores the `3389` mapping.
- **Automatic WAN IP / CGNAT Detection**: Queries the gateway via `GetExternalIPAddress` and clearly indicates whether your WAN IP is a public IPv4 address or behind carrier-grade NAT (`100.64.x.x`).
- **Zero-Dependency Single Executable**: Built on .NET Framework 4.8 — runs out of the box on Windows 10 / 11 with a footprint of only a few dozen KB.

## Features

- Automatically scans and prioritizes physical LAN adapters (filtering out Mihomo / Clash / WSL / Hyper-V virtual adapters)
- Supports custom external ports (default `3389`), forwarding both `TCP + UDP` to local `:3389` (tailored for modern RDP, balancing stability with low-latency UDP transport)
- Configurable lease duration: `Permanent (0s)`, `1 Hour (3600s)`, or `24 Hours (86400s)` for broad compatibility across modems and routers
- Periodic keep-alive checks (every 5 minutes by default) with automatic renewal if rules expire or disappear
- One-click copy of the connection address (`<WAN_IP>:<External_Port>`)
- Automatically copies itself to `C:\Program Files\RDP-UPnP\RDP-UPnP.exe` on launch and creates a Start Menu shortcut (`%APPDATA%\Microsoft\Windows\Start Menu\Programs\RDP-UPnP.lnk`)
- Supports launching on Windows startup and auto-enabling port mapping on startup
- Tray-less background operation: clicking the close button `X` hides the window to the background while keeping the mapping alive; double-click `RDP-UPnP.exe` again to restore the window. Clicking **彻底退出** (Quit Completely) inside the window forcefully removes existing `TCP+UDP :3389` mappings on the gateway before exiting

## Download

Download the latest `RDP-UPnP.exe` from [GitHub Releases](https://github.com/Chuhe2333/RDP-UPnP/releases/latest) and run it directly — no additional runtime installation required.

## Build from Source

No Visual Studio or extra SDK required — compile in one command using Windows' built-in `csc.exe`:

```powershell
.\build.ps1
```

The compiled executable will be placed at `dist\RDP-UPnP.exe`.

## Security Notice

- Make sure your Windows account uses a strong password, and consider mapping a high-numbered external port (e.g., `53389`) instead of exposing `3389` directly.
- If your modem/router WAN interface has a CGNAT private IP (such as `100.64.x.x`), IPv4 UPnP port forwarding only takes effect locally on the gateway and cannot be reached directly from the public internet. Contact your ISP to request a public IPv4 address, or use an encrypted overlay network such as Tailscale or WireGuard.
