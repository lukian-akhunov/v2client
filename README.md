# v2client

A portable VPN client for Windows 11 x64 built with WPF and Mihomo. The interface supports English and Russian. Import a subscription or individual server links, choose a local proxy, system proxy or TUN, and route traffic by application, domain or IP address.

**[Download for Windows x64](https://github.com/lukian-akhunov/v2client/releases/latest/download/v2client-Windows-x64.zip)** · [Releases](https://github.com/lukian-akhunov/v2client/releases) · [User guide](Guide.md)

## Get started

1. Extract the ZIP to a writable folder and run `v2client.exe`.
2. Select **Add profile** and enter your own subscription or server links. The package includes the **Default Russia** routing preset and geo databases. It contains no subscriptions.
3. Choose a server and click **Connect**. System proxy is the default. TUN requires administrator privileges.

Keep your `Data` folder private. It contains your settings and encrypted profiles.

## Updates

Starting with 2.7, open **Settings → Updates** to check manually or enable automatic installation. The client verifies the RSA signature on the update manifest and the SHA-256 digest of the ZIP. Disconnect to install. The app preserves `Data` and restarts disconnected.

If you use 2.6 or earlier, follow the [manual upgrade instructions](Guide.md#updates).

## Build

Windows 11 x64, .NET Framework 4.8 and PowerShell. From the repository directory run `./Build.ps1`. The output is `../v2client.exe`. Place the unmodified [Mihomo v1.19.35 windows-amd64-v1](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35) next to it as `mihomo.exe`. The expected SHA-256 is pinned in Engine.cs. Use `./Build.ps1 -Test` and `../Checks.exe --formats` for configuration tests.

## Publishing

Bump the assembly version, build and package a clean v2client directory. Sign the final ZIP using Sign-Release.ps1 in PowerShell 7 with the matching private signing key stored outside the repository. Publish the stable tag vX.Y.Z with assets v2client-Windows-x64.zip and update.txt. The updater accepts this repository's signed releases only. Forks must replace the repository URL and public verification key.

See [Guide.md](Guide.md) for dependencies and attribution. Mihomo and Twemoji have their own licenses in this repository.


