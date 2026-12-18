# v2client

Лёгкий клиент для Windows 11 x64 на WPF и Mihomo. Интерфейс на русском и английском языках, подписки и отдельные серверы, системный прокси, TUN и локальный прокси. Поддерживаются правила по приложениям, доменам и IP.

**[Скачать для Windows x64](https://github.com/lukian-akhunov/v2client/releases/latest/download/v2client-Windows-x64.zip)** · [Релизы](https://github.com/lukian-akhunov/v2client/releases) · [Руководство](Guide.md)

Распакуйте ZIP в доступную для записи папку и запустите `v2client.exe`. В архиве нет подписок. Профиль Default Russia и геоданные уже включены. TUN требует прав администратора. Никогда не публикуйте папку Data из используемой копии.

### Обновления

В разделе **Настройки → Обновления** можно проверить версию вручную или включить автоматическую установку. Для применения обновления нужно отключиться от VPN. Пакеты проверяются по подписи RSA и контрольной сумме SHA-256.

### Build

Windows 11 x64, .NET Framework 4.8 and PowerShell. From the repository directory run `./Build.ps1`. The output is `../v2client.exe`. Place the unmodified [Mihomo v1.19.35 windows-amd64-v1](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35) next to it as `mihomo.exe`. The expected SHA-256 is pinned in Engine.cs. Use `./Build.ps1 -Test` and `../Checks.exe --formats` for configuration tests.

### Publishing

Bump the assembly version, build and package a clean v2client directory. Sign the final ZIP using Sign-Release.ps1 in PowerShell 7 with the matching private signing key stored outside the repository. Publish the stable tag vX.Y.Z with assets v2client-Windows-x64.zip and update.txt. The updater accepts this repository's signed releases only. Forks must replace the repository URL and public verification key.

See [Guide.md](Guide.md) for dependencies and attribution. Mihomo and Twemoji have their own licenses in this repository.


