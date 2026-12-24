# v2client 2.9.4 for Windows 11

Extract the ZIP to a writable folder and keep `v2client.exe` next to `mihomo.exe`. You need Windows 11 x64, .NET Framework 4.8 and your own subscription or server links.

## First connection

1. Open **v2client.exe** and choose **Add connection**. Name the connection, paste your HTTPS subscription or individual links, then select **Save connection**.
2. Pick a server or choose **Fastest**. It tests the current server list once and selects the server with the lowest latency.
3. Click **Connect**. The default is **System proxy**. To change it, open **Settings** and save a different [connection mode](#connection-modes).

**Test latency** checks the list without switching servers. Each connection remembers your selection. While disconnected, **Last used** restores the last server that worked.

Closing the window sends v2client to the tray by default. Click the tray icon to reopen it, or right-click and choose **Quit** to disconnect and exit.

## Updates

Open **Settings → Updates** to visit GitHub or check for a release. To update manually, open this section and select **Check for updates**. If a newer stable release is available, choose **Download and install**. With automatic installation enabled, v2client checks GitHub 15 seconds after startup and every 12 hours thereafter.

The updater verifies the RSA signature on `update.txt` and compares the ZIP's SHA-256 digest with the signed value. To finish installation, disconnect the VPN, close any open editors and save your settings. The client waits until it is idle, preserves the existing `Data` folder and restarts disconnected. Reconnect when you are ready. The Windows executables do not carry Authenticode signatures.

**Upgrading from 2.6 or earlier** requires a manual update. Disconnect and quit from the tray. Back up your installation privately, then copy everything except `Data` from the extracted `v2client` folder into your existing folder. Replace matching files and launch `v2client.exe`.

## Home and server switching

Search by name, country, protocol, address or port. The address shown is the server endpoint. Your public exit IP may differ. Copying the address omits the port. Hover over a latency result to see when it was measured.

Select another server in the same connection to switch while connected. v2client checks it over HTTPS first. If the check fails, you stay on the original server. A successful switch keeps your port, session counters and routing rules. Apps using the previous server may briefly reconnect. Direct connections stay open.

**Download speed** and **Upload speed** show traffic handled by the engine, including direct routes and tests. They refresh about once a second while Home is visible. A dash means the next sample is pending. Session time keeps running in the background.

A green dot on the tray icon means the engine is running. It does not guarantee connectivity.

## Appearance and sign-in

Under **Settings**, choose Windows default, English or Russian for the interface language. The window uses Windows 11 Mica with your wallpaper tint. Choose Windows default, Light or Dark under **Settings**. Mica can look nearly solid on some wallpapers and Windows may flatten it while the window is inactive. Check Windows Settings → Personalization → Colors → Transparency effects. The native material does not display other apps behind the window.

| Setting | Enabled | Disabled |
| --- | --- | --- |
| Launch when I sign in | Windows launches the app | Open it manually |
| Start in the tray at sign-in | The window stays hidden at login | The window opens at login |
| Minimize (–) to tray | Hide the taskbar button | Keep the taskbar button |
| Close (×) to tray | Hide the window and keep the VPN running | Disconnect and quit |

**Connect when v2client starts** is independent. If you move the folder, disable launch at sign-in first and enable it from the new location afterward. Keep only one instance running.

## Connection modes

| Mode | What it covers |
| --- | --- |
| Local proxy | Point a compatible application to HTTP or SOCKS5 at 127.0.0.1 port 17890. Use remote DNS with SOCKS5 where available. Other applications keep their normal routes. |
| System proxy, default | Changes the current user's Windows proxy while connected. Only apps that honor it are covered. UDP, DNS and apps with independent proxy settings can bypass it. Existing PAC scripts or organization policies may interfere. |
| TUN | Install the optional service below or choose **Restart as administrator** for this session. This mode requests a virtual adapter, automatic and strict routes, port 53 interception and DNS over HTTPS. This changes device networking. |

Local and system modes expose an unauthenticated loopback port to other programs on this PC. Use the client on a trusted machine. The Connected status reflects a running engine and successful initial relay check. It cannot certify every app's path. **There is no kill switch.** Normal traffic can resume on disconnect or failure.

### TUN service mode

1. If you enabled **Run this program as an administrator** in the EXE's Compatibility tab, clear it first. Quit v2client from the tray and reopen it normally.
2. Choose **Settings → TUN → Install service**. Confirm the Windows prompt with the same administrator account. Only one account can install and use this service per PC.
3. Connect from Home. Disconnect, quit from the tray and reopen v2client to test a second connection without elevation.

Windows starts **v2client Tunnel** (V2ClientTunnel) as LocalSystem. It runs its own hash-checked copy of Mihomo in Program Files during TUN sessions. The desktop client sends the selected connection's server links and routing rules over a local pipe restricted to the installing account and SYSTEM. The service rebuilds the configuration in memory. It does not need the subscription URL or the saved profile database. Some Shadowsocks plugins are unsupported in service mode.

**Upgrading from 2.9.0** — Disconnect and choose **Update service** in Settings. Approve the Windows prompt. The installer replaces the service and keeps the existing connection profiles. If you already removed the preview service, choose **Install service** instead. A stopped service can be started from the same panel.

**Disconnecting** — Disconnect or choose **Quit** from the tray to end the session. Closing the window can leave the connection active if Close to tray is enabled. The service stays idle for the next session. To uninstall, disconnect and choose **Settings → TUN → Remove service** before deleting the portable folder. If shutdown cannot be confirmed, check the network adapter, DNS and routes before reconnecting.

## Connections

You can connect or disconnect during a latency check, including **Fastest**. The client cancels the pending check so late results cannot change the selected server.

While connected, you can add, edit, refresh or remove saved connections. Removing the active connection deletes it from the saved list immediately. The current server remains in memory until you disconnect. The running session keeps its original server, even if a refresh changes its credentials or removes it. You can still switch between unchanged servers from the original list. Disconnect before selecting a newly added or changed server or another connection.

Use **Connections** to select, edit, refresh or remove an entry. To import individual servers, choose **Add connection**, select individual links and paste one URI per line. A subscription may return plain text or Base64-encoded links. Refresh is manual or optional on launch for the active subscription. It contacts the subscription host directly. A failed refresh keeps the previous server list. A partially supported list imports the recognized entries and reports a skipped count. Check that count before relying on an updated list.

Supported inputs include common VLESS, VMess, Trojan, Shadowsocks, ShadowsocksR, Hysteria, Hysteria2, TUIC, AnyTLS, HTTP(S), SOCKS5 and WireGuard links. WireGuard expects a private key in the URI user information, a publickey parameter and address. Optional fields and transports differ between providers. Links explicitly requesting insecure TLS may be rejected. Use trusted providers. Arbitrary Clash YAML, sing-box or Xray JSON, QR import and complete feature compatibility with other clients are outside this build.

For REALITY, the app defaults to hybrid key exchange support unless explicitly disabled. It uses Chrome for a requested Edge fingerprint for compatibility. Server names are provided by the subscription. The protocol column reflects the parsed URI scheme. Country flags appear next to their country names.

## Routing

Drag the lower-right corner of a rule field to resize it. Double-click to reset. Field heights are shared across routing profiles.

Use **New** for an empty routing profile or **Duplicate** to copy the current rules. Choose **Edit** to rename a custom profile. Use **•••** for import, export and removal. Valid rule changes save automatically. The sidebar shows the selected routing profile. If the current session is using different rules, reconnect to apply the changes. Invalid entries are not committed.

### Routing profiles and applications

Choose one profile under **Routing** for sites and IPs and another under **Applications** for programs. You can switch either one independently. Reconnect to apply changes.

- **Disabled** in Routing sends traffic handled by the client through the VPN unless an application rule overrides it. **Disabled** in Applications leaves routing decisions to the site and IP rules.
- **Default Russia** is built in. Choose **Duplicate** to customize it or **New** to start with an empty profile.
- Under **Applications**, choose **New**, give the profile a name and click **Save**. Pick a running process or browse for an EXE. Choose **Through VPN**, **Direct** or **Block**. Rules match the executable name in any folder and take priority over site and IP rules, including blocks. Add helpers separately.

When upgrading, existing EXE rules move into separate application profiles. The active profile's app rules stay selected. Edited copies of Default Russia are preserved under a new name. The unused, empty Default profile is removed.

Routing exports include DNS settings, geo file URLs and routing rules. Review private addresses before sharing. Application profiles and subscriptions stay local. Import accepts v2client and Incy JSON. Older files with EXE rules create an additional application profile that you can select separately.

**Test detection** checks whether the engine can identify v2client on a local TCP connection. This test also runs before connecting with application rules. If it fails, v2client cancels the connection. A successful test cannot guarantee detection for every app, service or UDP flow. Unidentified connections follow the remaining rules. Set the default route to VPN if you want unmatched traffic to use the VPN.

### Russia and geo files

Select **Default Russia** in the top-left routing selector to use the supplied preset. The upgrade keeps your existing active route. The preset uses the VPN by default, blocks the supplied spy, torrent and ad groups, sends the specified sites through the VPN and sends the direct groups and ranges outside the VPN. The two supplied host overrides are included. Review them before connecting because they pin those hostnames to specific IP addresses.

**Geo files** downloads both V2Ray-format databases and caches the pair under Data/Geo. The ZIP includes a public database snapshot for the Russia preset. You can refresh manually or enable the daily check at connection time. If a scheduled refresh fails, the last verified pair remains available. The file names contain SHA-256 hashes. The client decodes the chosen groups into Mihomo rules locally. Click a group to copy its tag and paste it in a rule box, one entry per line. Only use sources you trust.

**DNS and priority** sets the order, domain strategy, DNS-over-HTTPS resolvers, TUN fake IP mode and host overrides. With AsIs, IP rules match literal destinations. IPIfNonMatch evaluates domain rules first and then allows resolution for IP rules. IPOnDemand allows resolution as an IP rule is reached. The engine can use these DNS settings only for lookups it handles. System proxy mode cannot control every application's DNS.

**Import** accepts an Incy routing JSON object with site and IP arrays, global proxy selection, private network bypass, rule order, domain strategy, geo URLs, DoH addresses, fake DNS and DNS hosts. It does not import provider metadata, file chunking, other DNS transports or Incy's update history. The supplied profile uses full files. IP data and host mappings can change over time.

The first matching rule wins. Default priority is block, proxy, direct. A domain matches itself and subdomains. Use full:example.com for exact names, geosite:youtube for a site group, and geoip:direct for an address group. Application matching depends on process detection and is best suited to TUN.

To send only certain sites through the VPN, choose **Direct** as the default and put those domains in **Through VPN**. To proxy everything except selected destinations, choose **Through VPN** and add exceptions in **Direct**. These rules only affect traffic that reaches the engine. A direct default can send most traffic outside the VPN even while the status says Connected.

## Storage and recovery

Data\profiles.dat is encrypted using Windows DPAPI for the current Windows user. It holds subscription credentials, cached links and settings. To share the app, send the original clean distribution ZIP. Do not copy a used installation or its Data folder to another device. Processes running as the same Windows account can decrypt it. Editing a connection reveals its URL or links. Engine configuration goes over a pipe. v2client verifies the bundled engine's SHA-256 before use. Latency checks contact Google gstatic through each tested server, with Cloudflare as a fallback. Live rate monitoring stops when the Home screen is hidden.

If a port is busy, choose another in Settings. If the Windows proxy remains set after an interruption, reopen the same copy of v2client to trigger recovery. If necessary, inspect Windows Settings → Network & internet → Proxy and restore your previous proxy. Do not delete the Data folder during an active connection. The app attempts to remove TUN on disconnect. Confirm routes and DNS after any abnormal shutdown.

## Source and build

Run `.\Build.ps1` from the repository root or the ZIP's `Source` folder. The output is `..\v2client.exe`. Place the engine next to it as `mihomo.exe`. The client checks its SHA-256 against the value in `Engine.cs`.

Run `..\Checks.exe --service` to exercise local IPC, concurrent probes and shutdown without changing Windows routes. With the bundled Geo data in the output directory, run `..\Checks.exe --service-geo` after the test build to validate Default Russia with application rules. For offline tests, run `.\Build.ps1 -Test` and then `..\Checks.exe --formats`. For live HTTP and SOCKS5 tests, pass an empty test folder to `..\Checks.exe` and supply the subscription URL on standard input. Keep the encrypted test data private.

The engine is the unmodified [Mihomo v1.19.35 Windows amd64 v1 release](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35). Its [source](https://github.com/MetaCubeX/mihomo/tree/v1.19.35) and included Mihomo-LICENSE.txt cover the separate engine. The client was built independently.

### Publishing

Bump the assembly version and package a clean copy without personal data. Use PowerShell 7 and `Sign-Release.ps1` to sign the final ZIP. Keep the private key outside the repository and release folder. Publish `v2client-Windows-x64.zip` and `update.txt` under the stable tag `vX.Y.Z`. Forks need their own repository URL and verification key in `Updates.cs`.

## Emoji attribution

[Twemoji 17.0.3](https://github.com/jdecked/twemoji/tree/v17.0.3) graphics by Twitter, Inc. and other contributors, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The original 72-pixel PNGs are repackaged without image modifications in Source/Emoji.zip and embedded into v2client.exe. See Twemoji-LICENSE.txt.
