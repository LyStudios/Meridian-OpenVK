# Meridian for OpenVK

Форк музыкального плеера [Meridian](https://github.com/artemshuba/meridian) (на базе `v5.5`), перенесённый на [OpenVkNetApi](https://github.com/LyStudios/OpenVkNetApi) для работы с [OpenVK](https://openvk.org).

## Возможности
- Работа через актуальный **OpenVkNetApi (`0.6.4`)** без зависимости от старого `VkLib`.
- Поддержка **выбора произвольной инстанции OpenVK** (по умолчанию `https://openvk.org`) — на экране входа и в настройках.
- Поддержка двухфакторной аутентификации (2FA) при входе.
- Воспроизведение аудио, плейлистов/альбомов, популярного, рекомендаций, поиска, ленты, аудио друзей и сообществ, публикация в статус и на стену, Last.FM скробблинг, локальная медиатека.

## Поддерживаемые ОС и мультитаргетинг
Проект собирается под две целевые платформы:
- **`net48` (.NET Framework 4.8)** — **Windows 7 SP1, Windows 8.1, Windows 10, Windows 11** (аудиодвижки `NAudio` и `Windows Media Player`, принудительная поддержка TLS 1.2).
- **`net10.0-windows10.0.19041.0` (.NET 10)** — **Windows 10 (1809+) и Windows 11** (включая `UWP MediaPlayer` с системными медиа-контролами SMTC, а также `NAudio` и `WMP`).

## Сборка
```powershell
dotnet build MeridianDesktop.sln -c Release
```

Сборка под конкретную платформу:
```powershell
# Windows 7 SP1 – Windows 11 (.NET Framework 4.8)
dotnet build Meridian\Meridian.csproj -f net48 -c Release

# Windows 10/11 (.NET 10)
dotnet build Meridian\Meridian.csproj -f net10.0-windows10.0.19041.0 -c Release
```
