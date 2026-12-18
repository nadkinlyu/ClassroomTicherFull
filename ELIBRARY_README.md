# Smart University — Elibrary Service

Микросервис интеграции с eLIBRARY.RU (порт **5085**).

## Запуск

```powershell
dotnet run --project src/SmartUniversity.Elibrary.Api --launch-profile http
dotnet test tests/SmartUniversity.Elibrary.Tests
```

- Swagger: http://localhost:5085/swagger
- БД: `smart_university_elibrary` (пароль через User Secrets, в appsettings — `CHANGE_ME`)
- Демо: логин `demo` / пароль `demo`; набор `samples/elibrary/publications.json`
- Science: `http://localhost:5083/`
- Live eLIBRARY выключен (`AllowLiveBrowser=false`)

Документация: `docs/ELIBRARY_*.md`.
