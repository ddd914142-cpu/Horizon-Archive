# Horizon Archive

Неофициальное приложение для Windows, которое помогает изучать каталог автомобилей Forza Horizon 6 и вести личную коллекцию. [English](#english)

> Проект готовится к первому выпуску. Данные и права на некоторые сторонние материалы ещё проверяются; актуальные ограничения описаны в [проверке лицензий](RELEASE-LICENSING-REVIEW.md).

## Возможности

- Каталог с поиском, фильтрами, таблицей и карточками; отметки полученных моделей и обновление каталога через интернет.
- Импорт доступного сохранения игры, отдельный гараж с повторяющимися экземплярами, характеристиками и распознанными улучшениями. Сохранение читается локально.
- Сравнение автомобилей и диаграммы характеристик; статистика каталога, коллекции и отдельных экземпляров гаража.
- Языки интерфейса, настройки таблиц и оформления, пользовательские темы и фоновые изображения или видео.
- Резервное копирование и восстановление данных приложения, журнал ошибок.

## Установка и запуск

Нужны Windows x64 и [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Основной архив **self-contained** включает .NET; для более компактного **framework-dependent** отдельно установите [.NET 10 Desktop Runtime для Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0).

Распакуйте архив целиком в отдельную папку и запустите `HorizonArchive.exe`. Папка `app` должна находиться рядом с ним. Для импорта гаража нужны доступное сохранение и данные установленной игры. Данные приложения хранятся отдельно в `%LOCALAPPDATA%\HorizonArchive`; перед обновлением создайте резервную копию. Подробности и устранение неполадок — в [инструкции пользователя](USER-README.md).

## Ограничения

PI автомобилей в гараже может вычисляться приблизительно; некоторые изображения и сведения об улучшениях могут отсутствовать. Доступность сохранения зависит от установки игры. Интернет нужен для обновления каталога; сохранённый каталог доступен локально. Журналы находятся в `%LOCALAPPDATA%\HorizonArchive\logs`; перед отправкой кому-либо проверьте их содержимое.

## Разработка и лицензии

Для сборки нужны .NET SDK 10, Windows и зависимости из NuGet. Сборка архива также требует Visual C++ Build Tools и Windows SDK. Команды приведены в [BUILD.md](BUILD.md). Оригинальный код проекта распространяется на условиях [GPL-3.0-only](LICENSE); сторонние компоненты сохраняют собственные условия и уведомления. Отдельные вопросы происхождения материалов остаются открытыми: см. [LICENSE-NOTICE.md](LICENSE-NOTICE.md) и [RELEASE-LICENSING-REVIEW.md](RELEASE-LICENSING-REVIEW.md).

Horizon Archive не связан с Microsoft или разработчиками Forza и не является их официальным продуктом.

## English

Horizon Archive is an unofficial Windows application for exploring the Forza Horizon 6 car catalogue and tracking a personal collection.

> The project is being prepared for its first release. The provenance and distribution rights of some third-party material are still under review; see the [licensing review](RELEASE-LICENSING-REVIEW.md).

### Features

- Search and filter the catalogue in table or card view, mark owned models, and update the catalogue online.
- Import an accessible game save into a separate garage with duplicate instances, ratings and recognized upgrades. Save data is read locally.
- Compare cars and their ratings; view catalogue, collection and individual garage statistics.
- Customize interface language, tables, appearance, themes and image or video backgrounds.
- Back up and restore application data and inspect error logs.

### Installation

Windows x64 and [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) are required. The recommended **self-contained** archive includes .NET; the smaller **framework-dependent** archive requires [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/10.0).

Extract the entire archive into its own folder and run `HorizonArchive.exe`. Keep the `app` folder beside it. Garage import requires an accessible save and installed game data. Application data is stored separately in `%LOCALAPPDATA%\HorizonArchive`; create a backup before updating. See the [user guide](USER-README.md) for details and troubleshooting.

### Limitations

Garage PI may be approximate; some images and upgrade details may be unavailable. Save availability depends on the game installation. Internet access is needed to update the catalogue; the stored catalogue is available offline. Logs are stored in `%LOCALAPPDATA%\HorizonArchive\logs`; review them before sharing.

### Development and licensing

Building requires Windows, .NET SDK 10 and NuGet dependencies. Packaging also requires Visual C++ Build Tools and the Windows SDK; see [BUILD.md](BUILD.md). Original project code is licensed under [GPL-3.0-only](LICENSE); third-party components retain their own licenses and notices. Some provenance questions remain unresolved: see [LICENSE-NOTICE.md](LICENSE-NOTICE.md) and [RELEASE-LICENSING-REVIEW.md](RELEASE-LICENSING-REVIEW.md).

Horizon Archive is not affiliated with or endorsed by Microsoft or the developers of Forza.
