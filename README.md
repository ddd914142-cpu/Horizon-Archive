# Horizon Archive

An unofficial Windows companion for the **Forza Horizon 6** car catalogue and your personal garage. Browse the car list, track your collection, inspect imported garage entries and compare their available ratings in one place.

[Download the latest release](https://github.com/ddd914142-cpu/Horizon-Archive/releases/latest) · [User guide](docs/USER-README.md#english-user-guide) · [Build from source](docs/BUILD.md) · [Русский](#русский)

## What you can do

### Explore the catalogue

- Search by name and filter by manufacturer, class, country, type, year, availability and acquisition method.
- Switch between a table and car cards, adjust the number of cards per row, sort entries and choose table columns.
- Mark models as owned, find missing cars and update the catalogue online. The saved catalogue is available offline.

### Manage your garage

- Find a supported local save or select a `C_ProfileData` file manually; select a profile when more than one is found.
- View individual garage entries, including duplicate cars, available ratings, recognised upgrades and previews. Imported save data is read locally.
- Open a car for its details and compare available ratings for 2–10 garage entries. The comparison chart lets you highlight entries, change contour visibility and select a reference car.

### Follow your collection

View statistics for the catalogue, your collection and garage, including breakdowns by class, manufacturer, type, year and acquisition method. Export the current list or garage entries as CSV; garage entries can also be exported as JSON.

### Make it yours

Change the interface language, scale, table layout, theme and backgrounds. The appearance settings support custom themes and image, GIF or video backgrounds. Use the data menu to back up and restore application data.

## Download and install

1. Open [Releases](https://github.com/ddd914142-cpu/Horizon-Archive/releases/latest) and download the Windows x64 ZIP that suits you:
   - **Self-contained** — recommended for most users; includes .NET.
   - **Framework-dependent** — smaller download; requires [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
2. Install [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) if it is not already available. Both variants require it.
3. Extract the **entire** ZIP to a folder and run `HorizonArchive.exe`. Keep the `app` folder next to the executable; do not run the application directly from the archive.

To import a garage, the game data and a supported save must be accessible on the PC. You can choose the game folder or import a save manually from the data menu if automatic discovery does not find it.

## Your data and known limitations

- Application data is stored separately from the executable in `%LOCALAPPDATA%\HorizonArchive`. Create a backup from the data menu before updating or transferring data.
- Garage PI may be approximate. Some upgrade names, ratings or previews may be unavailable, depending on the save and game data.
- An internet connection is needed to update the catalogue. Save availability depends on the game installation and profile.
- Logs are stored in `%LOCALAPPDATA%\HorizonArchive\logs`. Review logs and other files for personal information before sharing them.
- Version 1.0.0 was not tested on a clean Windows installation or in a real environment without WebView2. See the [user guide](docs/USER-README.md#english-user-guide) for troubleshooting.

## Building and licensing

Building requires Windows, .NET SDK 10 and the configured NuGet dependencies. Packaging also requires Visual C++ Build Tools and the Windows SDK; see [BUILD.md](docs/BUILD.md). Application code is in `src/`, the interface in `WebUI/`, tests and packaging tools in `tools/`, and documentation in `docs/`.

Original Horizon Archive code is licensed under [GPL-3.0-only](LICENSE). Third-party components retain their own notices and terms. The provenance and distribution rights of some included materials remain unresolved; see [LICENSE-NOTICE.md](docs/LICENSE-NOTICE.md) and [RELEASE-LICENSING-REVIEW.md](docs/RELEASE-LICENSING-REVIEW.md).

Horizon Archive is an unofficial project and is not affiliated with or endorsed by Microsoft or the developers of Forza.

---

## Русский

Horizon Archive — неофициальное приложение для Windows, которое помогает изучать каталог автомобилей **Forza Horizon 6** и вести личный гараж. Оно объединяет список машин, отметки коллекции, импорт гаража и сравнение доступных характеристик.

[Скачать последнюю версию](https://github.com/ddd914142-cpu/Horizon-Archive/releases/latest) · [Руководство пользователя](docs/USER-README.md) · [Сборка из исходников](docs/BUILD.md) · [English](#horizon-archive)

### Каталог

- Ищите автомобили и фильтруйте их по марке, классу, стране, типу, году, наличию и способу получения.
- Переключайтесь между таблицей и карточками, настраивайте число карточек в ряду, сортировку и столбцы таблицы.
- Отмечайте полученные модели, находите недостающие и обновляйте каталог через интернет. Сохранённый каталог доступен без подключения.

### Личный гараж

- Найдите поддерживаемое локальное сохранение автоматически или выберите файл `C_ProfileData` вручную; при наличии нескольких профилей выберите нужный.
- Просматривайте отдельные экземпляры, включая повторяющиеся машины, доступные характеристики, распознанные улучшения и превью. Импортируемое сохранение читается локально.
- Открывайте подробности машины и сравнивайте доступные характеристики 2–10 экземпляров. На диаграмме можно выделить машину, скрыть отдельные контуры и выбрать эталон.

### Коллекция и статистика

Статистика показывает данные каталога, коллекции и гаража, в том числе распределение по классам, маркам, типам, годам и способам получения. Текущий список и экземпляры гаража можно экспортировать в CSV; для экземпляров доступен также JSON.

### Настройки и данные

Меняйте язык интерфейса, масштаб, столбцы таблицы, тему и фон. Доступны пользовательские темы и фоны в виде изображений, GIF и видео. Через меню «Данные» можно создать и восстановить резервную копию.

### Установка и запуск

1. Откройте [страницу релизов](https://github.com/ddd914142-cpu/Horizon-Archive/releases/latest) и скачайте архив для Windows x64:
   - **Self-contained** — рекомендуется большинству пользователей; .NET уже включён.
   - **Framework-dependent** — занимает меньше места, но требует [.NET 10 Desktop Runtime для Windows x64](https://dotnet.microsoft.com/ru-ru/download/dotnet/10.0).
2. При необходимости установите [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) — он нужен обоим вариантам.
3. Распакуйте архив **целиком** и запустите `HorizonArchive.exe`. Папка `app` должна находиться рядом с программой; не запускайте EXE прямо из архива.

Для импорта гаража нужны доступные на компьютере данные игры и поддерживаемое сохранение. Если автоматический поиск ничего не нашёл, укажите папку игры или импортируйте сохранение вручную через меню «Данные».

### Хранение данных и ограничения

- Данные приложения хранятся отдельно от программы, в `%LOCALAPPDATA%\HorizonArchive`. Перед обновлением или переносом создайте резервную копию через меню «Данные».
- PI машин в гараже может вычисляться приблизительно. Некоторые названия улучшений, характеристики или превью могут отсутствовать в зависимости от сохранения и данных игры.
- Для обновления каталога нужен интернет. Доступность сохранения зависит от установки игры и профиля.
- Журналы находятся в `%LOCALAPPDATA%\HorizonArchive\logs`. Перед отправкой кому-либо проверьте журналы и другие файлы на наличие личных данных.
- Версия 1.0.0 не проверялась на чистой Windows и при реальном отсутствии WebView2. Подробности и устранение неполадок — в [руководстве пользователя](docs/USER-README.md).

### Сборка и лицензии

Для сборки нужны Windows, .NET SDK 10 и зависимости NuGet. Для упаковки также требуются Visual C++ Build Tools и Windows SDK; команды приведены в [BUILD.md](docs/BUILD.md). Код приложения находится в `src/`, интерфейс — в `WebUI/`, тесты и инструменты сборки — в `tools/`, документация — в `docs/`.

Оригинальный код Horizon Archive распространяется на условиях [GPL-3.0-only](LICENSE); сторонние компоненты сохраняют собственные условия и уведомления. Происхождение и права на некоторые включённые материалы остаются неустановленными: см. [LICENSE-NOTICE.md](docs/LICENSE-NOTICE.md) и [RELEASE-LICENSING-REVIEW.md](docs/RELEASE-LICENSING-REVIEW.md).

Horizon Archive — неофициальный проект, не связанный с Microsoft или разработчиками Forza и не являющийся их официальным продуктом.
