# v2client 2.7 for Windows 11

Open **v2client.exe** in a writable folder alongside **mihomo.exe**. No installer is needed. This is a local unsigned x64 build for .NET Framework 4.8. The window follows the Windows app theme at launch.

## First connection

1. Extract the distribution ZIP to a new folder. It starts without subscriptions or servers. In a new installation choose **Add profile**, enter a name, paste your HTTPS subscription and select **Save profile**.
2. Select a server or choose **Fastest**. Fastest tests the active profile and selects the lowest successful result. It does not keep switching servers.
3. Choose a mode under **Settings** and save. Return to **Home** and click **Connect**. v2client tests the selected relay before showing Connected.
4. Click **Test latency** while connected to measure the current profile without switching the active server. Choose **Last used** when disconnected to return to the last successful server after selecting another. Each profile also remembers your selection.
5. The close button hides the window by default. Click the tray icon or reopen the executable to show it. To disconnect and quit, right-click the tray icon and select **Quit**.

## Обновления

Внизу страницы настроек нажмите «Проверить обновления», затем «Скачать и установить». По желанию включите автоматическое обновление. Проверка выполняется через 15 секунд после запуска и каждые 12 часов. Для установки отключите VPN. Клиент проверит подпись, сохранит папку Data и перезапустится без подключения. После обновления подключитесь снова, когда будете готовы.

## Updates

Go to Settings → Updates to check manually or enable automatic installation. The app checks the latest stable GitHub release at startup and every 12 hours when enabled. It validates the signed manifest and ZIP digest, waits for disconnection and restarts without reconnecting. Your Data folder stays in place. The archive is signed for the built-in updater. Windows executables do not have an Authenticode certificate.

## Маршрутизация

В настройках оформления выберите «Как в Windows», English или Русский. Адрес сервера копируется без порта. Пинг проверяется общей кнопкой и после обновления подписки. Время последней проверки доступно в подсказке.

**Disabled** отключает правила маршрутизации. Всё, что попало в клиент, идёт через выбранный сервер. Программы, игнорирующие системный прокси, могут подключаться напрямую. Для перехвата трафика таких программ используйте TUN. Профиль Disabled защищён от изменения и удаления.

**Default Russia** содержит исходные правила Russia. Для экспериментов сделайте копию. В разделе маршрутизации можно сохранить JSON или скопировать его в буфер обмена. Экспорт содержит настройки DNS, адреса геофайлов, правила и названия EXE. Проверьте конфиденциальные адреса перед отправкой. Серверы и подписки в экспорт не входят. При импорте одноимённый профиль добавляется с номером.

**Приложения** используют тот же профиль, что и «Маршрутизация». Выберите запущенные процессы или файлы EXE. Правило применяется ко всем файлам с этим именем и имеет приоритет над правилами доменов и IP, включая блокировки. Вспомогательные процессы, фоновые службы и игры добавляются отдельно. Для изменения работающего подключения переподключитесь.

Кнопка «Проверить» проверяет распознавание процесса клиента через локальный TCP. Для профилей с правилами приложений тест выполняется и перед подключением. При сбое запуск этого профиля отменяется. Тест не гарантирует распознавание всех приложений, служб и UDP. Если движок не определит владельца конкретного соединения, применятся остальные правила профиля. Выберите VPN по умолчанию, если хотите направлять неизвестные соединения через VPN.

## Changes in 2.6

Disabled sends all traffic received by v2client to the selected server. Default Russia contains the original Russia rules. Routing imports v2client and Incy JSON and exports v2client routing JSON without server profiles. Review DNS, geo URLs, addresses and executable names before sharing.

Applications uses the current routing profile. EXE names match across folders and take priority over domain and IP rules, including blocks. Add helpers separately. Reconnect to apply changes. Use TUN for apps that ignore system proxies. Test detection verifies a local TCP connection from v2client itself. This check also runs before connecting with app rules. If the check fails, the connection is cancelled. Unrecognized connections still follow the remaining rules. Keep the default route set to VPN if unknown traffic should use the VPN.

## Reading the Home screen

The selected server's address and port appear under the server name. This is the configured endpoint. Your public exit address may differ. The app displays hostnames directly to avoid extra DNS lookups.

**Download speed** and **Upload speed** show current transfer rates measured by the local engine, updated about once per second while Home is visible. Units are bytes per second, with 1 MB/s equal to 1,000,000 bytes per second. Rates include direct traffic handled by the engine and can include tests. Traffic from other applications that bypass the engine is excluded. Zero indicates an idle interval. A dash means a sample is pending. Session shows elapsed time and continues while hidden.

## Switching servers

While connected, click another server in the current profile. The client keeps the existing selection while checking the candidate over HTTPS. If the check fails it retains the original selection. If it passes, v2client switches the running engine, remembers the selection, and asks it to close streams still using the old relay. Apps may briefly reconnect. Direct streams are left alone. This keeps the local port, current session counters and active routing rules in place. Changes to the routing profile take effect on the next full connection.

The N Slim tray icon shows a green dot when a session is active. The dot indicates engine state, not continuous connectivity verification. To update a stale subscription, disconnect first, open **Profiles**, select the subscription and click **Refresh**.

## Appearance and sign-in

The window uses Windows 11 Mica with your wallpaper tint. Choose Windows default, Light or Dark under **Settings**. Mica can look nearly solid on some wallpapers and Windows may flatten it while the window is inactive. Check Windows Settings → Personalization → Colors → Transparency effects. The native material does not display other apps behind the window.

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

Each row shows the address and port supplied by the profile. A hostname is shown when a link uses a hostname. The endpoint can differ from your public exit IP. The filter accepts a name, country, protocol, address or port. Color flags and other emoji are drawn locally from the embedded image set.

## Profiles

Use **Profiles** to select, edit, refresh or remove an entry. To import individual servers, choose **Add profile**, select individual links and paste one URI per line. A subscription may return plain text or Base64-encoded links. Refresh is manual or optional on launch for the active subscription. It contacts the subscription host directly. A failed refresh keeps the previous profile. A partially supported list imports the recognized entries and reports a skipped count. Check that count before relying on an updated profile.

Supported inputs include common VLESS, VMess, Trojan, Shadowsocks, ShadowsocksR, Hysteria, Hysteria2, TUIC, AnyTLS, HTTP(S), SOCKS5 and WireGuard links. WireGuard expects a private key in the URI user information, a publickey parameter and address. Optional fields and transports differ between providers. Links explicitly requesting insecure TLS may be rejected. Use trusted providers. Arbitrary Clash YAML, sing-box or Xray JSON, QR import and complete feature compatibility with other clients are outside this build.

For REALITY, the app defaults to hybrid key exchange support unless explicitly disabled. It uses Chrome for a requested Edge fingerprint for compatibility. Profile labels are provided by the subscription. The protocol column reflects the parsed URI scheme. Country flags appear next to their country names.

## Routing

Scroll down the single page from Rules to Geo files, then DNS and priority. Drag the lower-right corner of a multiline field vertically. Double-click the grip to reset its height or focus it and use the up and down arrow keys. The five field heights are saved separately for this installation and shared across routing profiles. The minimum field height is 108 device-independent pixels. The wheel moves the page when a field is unfocused. While editing, it scrolls the text first, then the surrounding page when it reaches the edge.

Use **New** for an empty routing profile or **Duplicate** to copy the current rules. Edit its name and use the selector at the top to switch. Valid changes save automatically after a short pause. **Save** checks them immediately. The selected routing profile applies to all server profiles. Changes made while connected take effect on reconnect. Invalid entries are not committed.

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

The engine is the unmodified [Mihomo v1.19.35 Windows amd64 v1 release](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35). Its [source](https://github.com/MetaCubeX/mihomo/tree/v1.19.35) and included Mihomo-LICENSE.txt cover the separate engine. The client was built independently. This build has no automatic updater or signing certificate.


## Emoji attribution

[Twemoji 17.0.3](https://github.com/jdecked/twemoji/tree/v17.0.3) graphics by Twitter, Inc. and other contributors, under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The original 72-pixel PNGs are repackaged without image modifications in Source/Emoji.zip and embedded into v2client.exe. See Twemoji-LICENSE.txt.
