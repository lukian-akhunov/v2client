# v2client 2.7 for Windows 11

Open **v2client.exe** in a writable folder alongside **mihomo.exe**. No installer is needed. The x64 client requires .NET Framework 4.8. By default, the window follows the Windows app theme at launch.

## First connection

1. Extract the distribution ZIP to a new folder. It starts without subscriptions or servers. In a new installation choose **Add profile**, enter a name, paste your HTTPS subscription and select **Save profile**.
2. Select a server or choose **Fastest**. Fastest tests the active profile and selects the lowest successful result. It does not keep switching servers.
3. Choose a mode under **Settings** and save. Return to **Home** and click **Connect**. v2client tests the selected relay before showing Connected.
4. Click **Test latency** while connected to measure the current profile without switching the active server. Choose **Last used** when disconnected to return to the last successful server after selecting another. Each profile also remembers your selection.
5. The close button hides the window by default. Click the tray icon or reopen the executable to show it. To disconnect and quit, right-click the tray icon and select **Quit**.

## Updates

Open **Settings → Updates** and select **Check for updates**. If a newer stable release is available, choose **Download and install**. With automatic installation enabled, v2client checks GitHub 15 seconds after startup and every 12 hours thereafter.

The updater verifies the RSA signature on `update.txt` and compares the ZIP's SHA-256 digest with the signed value. To finish installation, disconnect the VPN, close any open editors and save your settings. The client waits until it is idle, preserves the existing `Data` folder and restarts disconnected. Reconnect when you are ready. The Windows executables do not carry Authenticode signatures.

**Upgrading from 2.6 or earlier** requires a manual update. Disconnect and quit from the tray. Back up your installation privately, then copy everything except `Data` from the extracted `v2client` folder into your existing folder. Replace matching files and launch `v2client.exe`.

## Reading the Home screen

The selected server's address and port appear under the server name. This is the configured endpoint. Your public exit address may differ. The app displays hostnames directly to avoid extra DNS lookups.

**Download speed** and **Upload speed** show current transfer rates measured by the local engine, updated about once per second while Home is visible. Units are bytes per second, with 1 MB/s equal to 1,000,000 bytes per second. Rates include direct traffic handled by the engine and can include tests. Traffic from other applications that bypass the engine is excluded. Zero indicates an idle interval. A dash means a sample is pending. Session shows elapsed time and continues while hidden.

## Switching servers

While connected, click another server in the current profile. The client keeps the existing selection while checking the candidate over HTTPS. If the check fails it retains the original selection. If it passes, v2client switches the running engine, remembers the selection, and asks it to close streams still using the old relay. Apps may briefly reconnect. Direct streams are left alone. This keeps the local port, current session counters and active routing rules in place. Changes to the routing profile take effect on the next full connection.

The v2client tray icon shows a green dot when a session is active. The dot indicates engine state, not continuous connectivity verification. To update a stale subscription, disconnect first, open **Profiles**, select the subscription and click **Refresh**.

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
| TUN | Select TUN and choose Restart as administrator if prompted. Approve the Windows dialog under the same Windows account. This mode requests a virtual adapter, automatic and strict routes, port 53 interception and DNS over HTTPS. This changes device networking. It has only been configuration-tested. |

Local and system modes expose an unauthenticated loopback port to other programs on this PC. Use the client on a trusted machine. The Connected status reflects a running engine and successful initial relay check. It cannot certify every app's path. **There is no kill switch.** Normal traffic can resume on disconnect or failure.

## Server list

Each row shows the address and port supplied by the profile. A hostname is shown when a link uses a hostname. The endpoint can differ from your public exit IP. Copying the address omits the port. Use **Test latency** to check the list. Refreshing a subscription also triggers a latency check. Hover over the result to see when it was last tested. The filter accepts a name, country, protocol, address or port. Color flags and other emoji are drawn locally from the embedded image set.

## Profiles

Use **Profiles** to select, edit, refresh or remove an entry. To import individual servers, choose **Add profile**, select individual links and paste one URI per line. A subscription may return plain text or Base64-encoded links. Refresh is manual or optional on launch for the active subscription. It contacts the subscription host directly. A failed refresh keeps the previous profile. A partially supported list imports the recognized entries and reports a skipped count. Check that count before relying on an updated profile.

Supported inputs include common VLESS, VMess, Trojan, Shadowsocks, ShadowsocksR, Hysteria, Hysteria2, TUIC, AnyTLS, HTTP(S), SOCKS5 and WireGuard links. WireGuard expects a private key in the URI user information, a publickey parameter and address. Optional fields and transports differ between providers. Links explicitly requesting insecure TLS may be rejected. Use trusted providers. Arbitrary Clash YAML, sing-box or Xray JSON, QR import and complete feature compatibility with other clients are outside this build.

For REALITY, the app defaults to hybrid key exchange support unless explicitly disabled. It uses Chrome for a requested Edge fingerprint for compatibility. Profile labels are provided by the subscription. The protocol column reflects the parsed URI scheme. Country flags appear next to their country names.

## Routing

Scroll down the single page from Rules to Geo files, then DNS and priority. Drag the lower-right corner of a multiline field vertically. Double-click the grip to reset its height or focus it and use the up and down arrow keys. The five field heights are saved separately for this installation and shared across routing profiles. The minimum field height is 108 device-independent pixels. The wheel moves the page when a field is unfocused. While editing, it scrolls the text first, then the surrounding page when it reaches the edge.

Use **New** for an empty routing profile or **Duplicate** to copy the current rules. Edit its name and use the selector at the top to switch. Valid changes save automatically after a short pause. **Save** checks them immediately. The selected routing profile applies to all server profiles. Changes made while connected take effect on reconnect. Invalid entries are not committed.

### Routing profiles and applications

**Disabled** sends all traffic that reaches the client through the selected server. You cannot edit or delete this profile. Apps that ignore the system proxy may still connect directly. Use TUN to capture their traffic.

**Default Russia** contains the original Russia rules. Duplicate it before experimenting. You can save the routing profile as JSON or copy it to the clipboard. Exports include DNS settings, geo file URLs, rules and executable names. Review these for private addresses before sharing. Server profiles and subscriptions are excluded. You can import v2client or Incy routing JSON. If the name is already in use, the imported profile gets a numeric suffix.

**Applications** uses the current routing profile. Select running processes or browse for EXE files. A rule matches every executable with that name across folders and takes priority over domain and IP rules, including blocks. Add helpers, background services and games separately. Reconnect to apply changes.

**Test detection** checks whether the engine can identify v2client on a local TCP connection. This test also runs before connecting with application rules. If it fails, v2client cancels the connection. A successful test cannot guarantee detection for every app, service or UDP flow. Unidentified connections follow the remaining rules. Set the default route to VPN if you want unmatched traffic to use the VPN.

### Russia and geo files

Select **Default Russia** in the top-left routing selector to use the supplied preset. The upgrade keeps your existing active route. The preset uses the VPN by default, blocks the supplied spy, torrent and ad groups, sends the specified sites through the VPN and sends the direct groups and ranges outside the VPN. The two supplied host overrides are included. Review them before connecting because they pin those hostnames to specific IP addresses.

**Geo files** downloads both V2Ray-format databases and caches the pair under Data/Geo. The ZIP includes a public database snapshot for the Russia preset. You can refresh manually or enable the daily check at connection time. If a scheduled refresh fails, the last verified pair remains available. The file names contain SHA-256 hashes. The client decodes the chosen groups into Mihomo rules locally. Click a group to copy its tag and paste it in a rule box, one entry per line. Only use sources you trust.

**DNS and priority** sets the order, domain strategy, DNS-over-HTTPS resolvers, TUN fake IP mode and host overrides. With AsIs, IP rules match literal destinations. IPIfNonMatch evaluates domain rules first and then allows resolution for IP rules. IPOnDemand allows resolution as an IP rule is reached. The engine can use these DNS settings only for lookups it handles. System proxy mode cannot control every application's DNS.

**Import** accepts an Incy routing JSON object with site and IP arrays, global proxy selection, private network bypass, rule order, domain strategy, geo URLs, DoH addresses, fake DNS and DNS hosts. It does not import provider metadata, file chunking, other DNS transports or Incy's update history. The supplied profile uses full files. IP data and host mappings can change over time.

The first matching rule wins. Default priority is block, proxy, direct. A domain matches itself and subdomains. Use full:example.com for exact names, geosite:youtube for a site group, geoip:direct for an address group and app:program.exe for application rules. Application matching depends on process detection and is best suited to TUN.

To send only certain sites through the VPN, choose **Direct** as the default and put those domains in **Through VPN**. To proxy everything except selected destinations, choose **Through VPN** and add exceptions in **Direct**. Click **Save**. These rules only affect traffic that reaches the engine. A direct default can send most traffic outside the VPN even while the status says Connected.

## Storage and recovery

Data\profiles.dat is encrypted using Windows DPAPI for the current Windows user. It holds subscription credentials, cached links and settings. To share the app, send the original clean distribution ZIP. Do not copy a used installation or its Data folder to another device. Processes running as the same Windows account can decrypt it. Editing a profile reveals its URL or links. Engine configuration goes over a pipe. v2client verifies the bundled engine's SHA-256 before use. Latency checks contact Google gstatic through each tested server, with Cloudflare as a fallback. Live rate monitoring stops when the Home screen is hidden.

If a port is busy, choose another in Settings. If the Windows proxy remains set after an interruption, reopen the same copy of v2client to trigger recovery. If necessary, inspect Windows Settings → Network & internet → Proxy and restore your previous proxy. Do not delete the Data folder during an active connection. The app attempts to remove TUN on disconnect. Confirm routes and DNS after any abnormal shutdown.

## Source and build

The Source folder includes the WPF client, layout, icon, build script and checks. Use PowerShell from Source with .\Build.ps1 for the app or .\Build.ps1 -Test for Checks.exe. Run ..\Checks.exe --formats for offline samples. To perform live HTTP and SOCKS5 tests, run ..\Checks.exe with a new, empty test folder as its sole argument and supply the subscription URL on standard input. This writes an encrypted test profile. Keep test folders private.

The engine is the unmodified [Mihomo v1.19.35 Windows amd64 v1 release](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35). Its [source](https://github.com/MetaCubeX/mihomo/tree/v1.19.35) and included Mihomo-LICENSE.txt cover the separate engine. The client was built independently.

## Emoji attribution

[Twemoji 17.0.3](https://github.com/jdecked/twemoji/tree/v17.0.3) graphics by Twitter, Inc. and other contributors, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The original 72-pixel PNGs are repackaged without image modifications in Source/Emoji.zip and embedded into v2client.exe. See Twemoji-LICENSE.txt.
