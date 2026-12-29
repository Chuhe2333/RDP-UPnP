<div align="center">

<img src="assets/icon.png" alt="RDP-UPnP" width="112" />

# RDP-UPnP

**UPnP Port Forwarding & Auto Keep-Alive Utility for Windows Remote Desktop (RDP)**

[简体中文](README.md) · English

</div>

---

## What It Does

- **One-Click RDP Port Mapping**: Maps an external port on your router/modem (default `3389`, customizable) to local `:3389` over both `TCP` and `UDP` via UPnP.
- **Bypasses Proxy & Virtual Adapter Interference**: Filters out Clash / Mihomo / WSL / Hyper-V virtual adapters, binds directly to your physical LAN adapter for SSDP discovery, and bypasses system proxies for SOAP requests.
- **Auto Keep-Alive & Reboot Recovery**: Supports `Permanent (0s)`, `1 Hour (3600s)`, and `24 Hours (86400s)` leases (automatically falling back to a finite lease if permanent is unsupported), checks mappings every 5 minutes by default, and restores rules after expiry or router reboots.
- **WAN IP & CGNAT Detection**: Fetches your gateway's external IP, identifies public IPv4 vs. carrier-grade NAT (`100.64.x.x`), and provides one-click copy for `<WAN_IP>:<External_Port>`.
- **Lightweight Background Operation**: Zero-dependency single executable for Windows 10 / 11 with optional Windows startup, auto-mapping on launch, and tray-less background keep-alive.

---

## Usage

### 1. Download & Run

1. Download the latest `RDP-UPnP.exe` from [GitHub Releases](https://github.com/Chuhe2333/RDP-UPnP/releases/latest).
2. Double-click to run (on launch, it automatically copies itself to `C:\Program Files\RDP-UPnP\RDP-UPnP.exe` and adds a Start Menu shortcut).

### 2. Enable Mapping & Daily Controls

1. Verify that your **physical LAN adapter** is selected, adjust the **external port**, **lease duration**, and **check interval** if needed, then start mapping.
2. Copy the generated `<WAN_IP>:<External_Port>` address and connect from your RDP client.
3. Optionally enable **Launch on Windows startup** and **Auto-map on startup**.
4. **Background & Exit Behavior**:
   - Clicking the window close button `X` hides the app to the background while keeping mappings alive; launch `RDP-UPnP.exe` again to restore the window.
   - Clicking **彻底退出 (Quit Completely)** removes the gateway's `TCP + UDP` port mappings before exiting.

### 3. Build from Source (Optional)

No Visual Studio or extra SDK required — compile with Windows' built-in `csc.exe`:

```powershell
.\build.ps1
```

The output binary is generated at `dist\RDP-UPnP.exe`.

---

## Tips & Notes

- **Enable UPnP on Your Router**: Ensure UPnP is enabled in your modem or primary router settings before use.
- **Public IP vs. CGNAT**: If your WAN IP is a CGNAT address (such as `100.64.x.x`), IPv4 UPnP mappings cannot be reached directly from the public internet. Request a public IPv4 address from your ISP or use an overlay network like Tailscale or WireGuard.
- **Security Recommendation**: Use a strong Windows account password and map a high-numbered external port (e.g., `53389`) instead of exposing default port `3389`.
- **Config File Location**: Settings are saved at `%APPDATA%\RDP-UPnP\config.ini`.
