# Мобильный модуль Elibrary

Путь: `src/SmartUniversity.Mobile/Modules/Elibrary`

Экраны (C# UI по образцу Science):

- Подключение / аккаунт — `ElibraryHomePage` (маршрут `elibrary`)
- История — `elibrary-history`
- Настройки — `elibrary-settings`
- Импорт файла — `elibrary-import`

Карточка на Home: «Интеграция с eLIBRARY» → `elibrary`.

`ServiceEndpoints`: порт **5085** (`10.0.2.2` для Android emulator).

AppShell / Identity / MauiProgram не переписывались: регистрация через существующий `ElibraryModule` в `IAppModule`.
