# Horizon Archive — запуск

Кандидат в релиз для Windows x64. Распакуйте весь ZIP в отдельную папку и запустите `HorizonArchive.exe`. Не запускайте EXE прямо из архива и не отделяйте его от остальных файлов.

Папка `app` содержит приложение и его служебные файлы; она должна оставаться рядом с `HorizonArchive.exe`.

## Что требуется

- Windows x64.
- Основной архив `self-contained` уже включает .NET. Для компактного архива `framework-dependent` отдельно нужен [.NET 10 Desktop Runtime для Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) — именно **Desktop Runtime**, не только .NET Runtime.
- [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) — если он ещё не установлен, установите Evergreen Runtime.

На странице .NET найдите раздел **Run apps → .NET Desktop Runtime** и выберите установщик **Windows x64**; SDK для запуска не требуется. На странице WebView2 можно выбрать Evergreen Bootstrapper с загрузкой через интернет или Evergreen Standalone Installer **x64** для установки без интернета. Сам браузер Microsoft Edge не заменяет проверку установленного WebView2 Runtime.

При запуске обновлённой версии распакуйте её в отдельную папку. Настройки и данные приложения хранятся отдельно, в `%LOCALAPPDATA%\HorizonArchive`. Рекомендуется сохранять резервную копию через меню «Данные».

## Если что-то не работает

- **EXE из framework-dependent не открывается или просит установить .NET:** установите .NET 10 Desktop Runtime x64 либо используйте архив self-contained.
- **Пустое окно или ошибка WebView2:** установите или восстановите WebView2 Runtime и перезапустите приложение.
- **Игра не найдена:** в меню «Данные» выберите «Указать папку игры…» и укажите папку игры или её `Content`.
- **Сохранение не найдено:** используйте «Импорт из файла сейва…» и выберите `C_ProfileData`. Доступность сохранения зависит от версии и способа установки игры.

Приложение читает данные игры локально; PI автомобилей гаража может рассчитываться приблизительно. Работа на разных компьютерах и при отсутствии WebView2 ещё требует проверки.

## Работа с приложением

Horizon Archive — неофициальное приложение, не связанное с Microsoft или разработчиками игры. Во вкладке «Каталог» можно искать и фильтровать машины, переключать таблицу и карточки и отмечать полученные модели. Для сравнения выберите несколько машин; подробности автомобиля показывают характеристики и установленные улучшения. Статистика отдельно учитывает модели и экземпляры гаража.

В настройках доступны язык, оформление, масштаб, пользовательские темы и фоны. Для импорта гаража используйте кнопку обновления гаража и выберите нужный профиль, если их несколько. Приложение предназначено для чтения сохранения, а не для его изменения. Интернет требуется для обновления каталога; локально сохранённый каталог доступен без подключения.

Перед обновлением создайте резервную копию и сохраните её вне папки данных. Восстановление доступно в том же меню «Данные». При ошибке импорта проверьте профиль и дождитесь завершения записи сохранения игрой. Часть сведений об улучшениях и превью может отсутствовать.

Сообщая об ошибке владельцу проекта, укажите версию из имени архива, версию Windows, свои действия и точный текст ошибки. Не отправляйте сохранения, личные данные или журналы, не проверив их содержимое. Публичный канал сообщений об ошибках пока не определён. Лицензии сторонних компонентов находятся в `licenses`, исходные материалы — в `source`.

Журналы ошибок находятся в `%LOCALAPPDATA%\HorizonArchive\logs`; папку также можно открыть в настройках. В них записываются время, операция, этап запуска, тип и код ошибки, версии приложения, Windows и .NET. Текст исключений, пути и содержимое сохранений не записываются. Журнал охватывает ошибки, обработанные приложением, и может отсутствовать, если оно не смогло запуститься или записать файл.

## English user guide

Horizon Archive is an unofficial application for browsing the Forza Horizon 6 catalogue and your garage, comparing cars and tracking a collection. It is not affiliated with or endorsed by Microsoft or the game developers. This release candidate has not yet been verified on a clean Windows installation.

### Requirements and installation

You need Windows x64 and [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) (Evergreen). The main **self-contained** archive includes .NET. The smaller **framework-dependent** archive requires [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0); install the **Desktop Runtime**, not just the regular .NET Runtime. Reading a garage requires an accessible game installation and save.

On the .NET download page, find **Run apps → .NET Desktop Runtime** and select the **Windows x64** installer; the SDK is not needed to run the app. For WebView2, choose the Evergreen Bootstrapper for an online installation or the Evergreen Standalone Installer **x64** for offline installation. Having the Microsoft Edge browser does not by itself establish that WebView2 Runtime is installed.

Extract the **entire** ZIP to a separate folder and run `HorizonArchive.exe`. Do not run it directly from the archive or separate it from the other files. Updating the catalogue requires an Internet connection; the locally stored catalogue can be browsed offline.

Keep the `app` folder beside `HorizonArchive.exe`; it contains the application and its supporting files.

### Getting started

- Use the catalogue tab to search, filter, switch between table and cards, and mark owned models. The update button requests the latest catalogue.
- On the garage tab, use the garage update button to find and import a profile. If the game or save is not found, use the data menu to choose the game folder or import `C_ProfileData` manually. Select the appropriate profile if several are found. The application is intended to read, not modify, the game save.
- Select cars to compare them; open car details for ratings and installed upgrades. Statistics distinguish the catalogue, collection and individual garage entries.
- Settings control language, appearance, scale and other preferences, including custom themes and backgrounds.

### Data, backups and updates

By default, user data is stored in `%LOCALAPPDATA%\HorizonArchive`. Use the data menu to create a backup, keep it outside that folder, and restore it when needed. Before updating, make a backup, then extract the new version into a separate folder and run it; your data is stored separately from the application.

### Troubleshooting

- If the framework-dependent EXE does not start or asks for .NET, install .NET 10 Desktop Runtime x64 or use the self-contained archive. For a blank window or WebView2 error, install or repair WebView2 Runtime and restart the application.
- If the game is not found, select its installation folder or `Content` from the data menu. If the profile is not found, try importing `C_ProfileData` manually.
- If import fails, check that the correct profile is selected and the game has finished writing the save. Back up your data first.
- When reporting an issue to the project owner, include the version from the archive name, Windows version, steps, exact error text and, if useful, a screenshot. Do not share saves, personal data or logs without checking their contents. A public issue-reporting channel has not yet been established.

Garage PI may be approximate; some upgrade details and previews may be unavailable. Save availability depends on the game installation. Third-party notices are in `licenses`; source materials are in `source`.

Error logs are stored in `%LOCALAPPDATA%\HorizonArchive\logs` and can also be opened from settings. They record time, operation, startup stage, error type and code, and app, Windows and .NET versions. Exception messages, paths and save contents are not recorded. Logs cover errors handled by the app and may be absent if it cannot start or write the file.
