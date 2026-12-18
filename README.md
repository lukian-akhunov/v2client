# v2client

I MEGA SWARMED AND MEGA COOKED this client for my own use because I wanted a lightweight VPN client that looks and feels native to Windows 11. If you find it useful too, feel free to use it. Built with WPF and [Mihomo](https://github.com/MetaCubeX/mihomo). Import a subscription or individual server links, then route traffic by application, domain or IP range.

**[Download for Windows 11 x64](https://github.com/lukian-akhunov/v2client/releases/latest/download/v2client-Windows-x64.zip)** · [User guide](Guide.md) · [Releases](https://github.com/lukian-akhunov/v2client/releases)

## Features

- **Protocols** — VLESS with REALITY, VMess, Trojan, Shadowsocks, Hysteria2, TUIC, WireGuard and [more](Guide.md#connections).
- **Connection modes** — Windows system proxy, TUN or a local HTTP and SOCKS5 proxy.
- **Split tunneling** — Send traffic through the VPN, connect directly or block it. Switch application rules independently of domain and IP rules.
- **Routing** — GeoSite and GeoIP lists, DNS over HTTPS, host overrides and JSON import and export.
- **Default Russia** — Select this built-in preset under **Routing** to use rules adapted from [RoscomVPN Routing](https://github.com/hydraponique/roscomvpn-routing).
- **Server selection** — Test latency across a subscription or switch servers during a session.
- **Windows integration** — Portable x64 build, English and Russian UI, tray controls and signed updates.

## Screenshots

<p>
  <img src="screenshots/home-light.png" width="49%" alt="Server selection and latency controls in light mode">
  <img src="screenshots/home-dark.png" width="49%" alt="Server selection and latency controls in dark mode">
  <img src="screenshots/routing.png" width="49%" alt="Routing rules for domains and IP ranges">
  <img src="screenshots/applications.png" width="49%" alt="Separate VPN and direct routes for individual applications">
</p>

## Quick start

Extract the ZIP to a writable folder and run `v2client.exe`. Under **Connections**, choose **Add connection** and enter your own HTTPS subscription or server links. Select a server on **Home** and click **Connect**.

System proxy is the default. For apps that ignore the Windows proxy, choose TUN in **Settings**. The [optional TUN service](Guide.md#tun-service-mode) needs administrator approval for setup. You can then connect from a regular Windows session.

[Build from source](Guide.md#source-and-build) · [Updates](Guide.md#updates)

<sub>Developed with OpenAI Codex.</sub>
