# Meridian for OpenVK

Форк десктопного музыкального плеера [Meridian](https://github.com/artemshuba/meridian) (WPF, на базе `v5.5`), перенесённый на [OpenVkNetApi](https://github.com/LyStudios/OpenVkNetApi) для работы с [OpenVK](https://openvk.org).

## Скриншоты

![Meridian for OpenVK — Моя музыка](docs/screenshots/main.png)

<details>
<summary>Экран входа</summary>

![Meridian for OpenVK — Вход](docs/screenshots/login.png)

</details>

## Возможности
- Работа через актуальный **OpenVkNetApi (`0.6.4`)** без зависимости от устаревшего `VkLib`.
- **Выбор любой инстанции OpenVK** (по умолчанию `https://openvk.org`) на экране входа и в настройках + поддержка **2FA**.
- **Скачивание треков, альбомов/плейлистов, дискографии исполнителя и всей библиотеки** с отображением прогресса и отменой.
- **Полная подгрузка треков, альбомов и популярного** с пагинацией без искусственного лимита на количество записей.
- **Обложки и информация об исполнителях/альбомах** через **Deezer** с фоллбэком на данные OpenVK; **Last.FM** используется для скробблинга.
- Воспроизведение аудио, плейлистов, популярного, рекомендаций, поиска, ленты, аудио друзей и сообществ, трансляция в статус, публикация на стену, локальная медиатека, компактный режим и глобальные хоткеи.
- **Плавные анимации и прокрутка на любых герцовках (60 / 120 / 144 / 240 Гц)**, поддержка Precision Touchpad, GPU-кэширование фонового размытия и `PerMonitorV2` DPI.

## Скачать
Готовые сборки автоматически публикуются в разделе [**Releases**](https://github.com/LyStudios/Meridian-OpenVK/releases/latest) при каждом коммите в `master`:
- **`*-win10-x64-standalone.exe`** — автономный однофайловый `.exe` для Windows 10/11 (не требует установленного .NET).
- **`*-win10-net10-x64-portable.zip`** — портативная сборка на .NET 10 для Windows 10/11.
- **`*-win7-net48-portable.zip`** — портативная сборка на .NET Framework 4.8 для **Windows 7 SP1 / 8.1 / 10 / 11**.

## Поддерживаемые ОС и мультитаргетинг
- **`net48` (.NET Framework 4.8)** — **Windows 7 SP1, Windows 8.1, Windows 10, Windows 11** (аудиодвижки `NAudio` и `Windows Media Player`, TLS 1.2).
- **`net10.0-windows10.0.19041.0` (.NET 10)** — **Windows 10 (1809+) и Windows 11** (`UWP MediaPlayer` с системными медиа-контролами SMTC, а также `NAudio` и `WMP`).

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

## См. также
- [Meridian for OpenVK (UWP)](https://github.com/LeenzeryDev/meridian-uwp-ovk) — версия для Windows 10/11 и Windows 10 Mobile (Lumia).
