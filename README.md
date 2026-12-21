<div align="center">

<img src="assets/icon.png" alt="RDP-UPnP" width="128" />

# RDP-UPnP

**专为 Windows 远程桌面（RDP, TCP+UDP 3389）设计的轻量级 UPnP 端口映射与自动保活工具**

简体中文 | [English](README.en.md)

</div>

---

## 为什么做这个工具？

- **绕过 Clash / Mihomo / VPN 路由干扰**：Windows 自带的 `HNetCfg.NATUPnP` 在开启 TUN 代理时容易将 SSDP 发现包发往虚拟网卡导致找不到网关。本工具直接绑定所选物理网卡 IP 发送 SSDP 组播，且 SOAP 请求强制绕过系统代理直连网关。
- **UPnP 过期与光猫重启自动恢复**：支持优先申请永久租期（`0s`）并在路由器不支持时自动回退有限租期（`3600s`），同时内置定时巡检保活——一旦检测到映射过期、租期临近或光猫重启导致规则丢失，自动重新发现网关并补上 `3389` 映射。
- **WAN IP / CGNAT 自动识别**：自动查询网关 `GetExternalIPAddress`，直观提示当前是否为公网 IPv4 或运营商 CGNAT 内网（`100.64.x.x`）。
- **零依赖单文件**：基于 .NET Framework 4.8，Windows 10 / 11 开箱即用，体积仅数十 KB。

## 功能特性

- 自动扫描并优先选中物理局域网网卡（自动过滤 Mihomo / Clash / WSL / Hyper-V 虚拟网卡）
- 支持自定义外网端口（默认 `3389`），同时将 `TCP + UDP` 映射至本机 `:3389`（专精现代 RDP，兼顾稳定性与 UDP 低延迟）
- 租期模式可选：`永久 (0s)`、`1 小时 (3600s)`、`24 小时 (86400s)`，自动兼容不同光猫/路由器
- 定时巡检保活（默认每 5 分钟检查一次，丢失/过期自动续期）
- 一键复制连接地址（`<WAN_IP>:<外网端口>`）
- 启动后自动将自身同步复制到 `C:\Program Files\RDP-UPnP\RDP-UPnP.exe`，并自动在开始菜单（`%APPDATA%\Microsoft\Windows\Start Menu\Programs\RDP-UPnP.lnk`）创建快捷方式
- 支持 Windows 开机自动启动、启动后自动开启映射
- 无托盘常驻：点击关闭 `X` 隐藏到后台继续保活，再次双击 `RDP-UPnP.exe` 即可唤回主窗口；点击窗口内「彻底退出」强制清理网关上的 `TCP+UDP :3389` 旧映射并结束进程

## 下载使用

直接前往 [GitHub Releases](https://github.com/Chuhe2333/RDP-UPnP/releases/latest) 下载 `RDP-UPnP.exe` 双击运行即可，无需安装额外运行库。

## 本地构建

无需安装 Visual Studio 或额外 SDK，Windows 自带 `csc.exe` 即可一键编译：

```powershell
.\build.ps1
```

编译产物位于 `dist\RDP-UPnP.exe`。

## 安全提示

- 请确保你的 Windows 账户使用强密码，并建议外网映射使用高位端口（如 `53389`）而非直接暴露 `3389`。
- 若光猫 WAN 口为 CGNAT 内网 IP（如 `100.64.x.x`），IPv4 UPnP 映射仅在光猫本地生效，外网无法直连，建议联系运营商开通公网 IP 或使用 Tailscale / WireGuard 等加密组网方案。
