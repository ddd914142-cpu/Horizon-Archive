# Horizon Archive 1.0.0-rc.12-dev

Внутренняя тестовая сборка Windows x64; не опубликована и не является финальной.

- Автозапуск новых установок указывает на корневой запускатор; существующая запись внутреннего EXE распознаётся и не меняется автоматически.
- Из пользовательской сборки исключены PDB и XML-документация WebView2; исходные и отладочные сборки остаются доступны разработчику.
- В архив исходников добавлены тесты и GarageProbe без bin/obj. В корне добавлены лицензия GPL-3.0-only и отдельное пояснение о сторонних материалах.
- Происхождение отдельных бинарных ресурсов и условия использования материалов из Forza Mod Tool остаются неустановленными. См. RELEASE-LICENSING-REVIEW.md; наличие лицензии не подтверждает права на сторонние материалы.

Self-contained содержит .NET; нужен WebView2 Runtime. PI гаража может быть приблизительным.

## English

Internal Windows x64 development build, not a public release. New startup registrations target the root launcher and existing inner-executable registrations remain recognized. PDB files and WebView2 XML documentation are omitted from the user build. The source bundle includes tests, GarageProbe source, GPL-3.0-only license text and a third-party notice. Provenance of certain binary resources and terms for some Forza Mod Tool material remain unresolved; see RELEASE-LICENSING-REVIEW.md. Self-contained includes .NET but requires WebView2 Runtime. Garage PI can be approximate.
