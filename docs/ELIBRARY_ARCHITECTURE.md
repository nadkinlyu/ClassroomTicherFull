# Архитектура Elibrary Service

Порт: **5085**. База: `smart_university_elibrary`.

## Слои

- Controllers — REST API `/api/elibrary/*`
- Services — подключение аккаунта, синхронизация, доставка в Science
- Providers — Mock / File / Browser / Api за общим `IElibraryProvider`
- Workers — `ElibraryBackgroundWorker` (очередь sync + retry delivery)
- Data — EF Core + PostgreSQL, Data Protection keys в БД

## Поток

1. JWT → TeacherId из `sub` / NameIdentifier
2. Connect / Import-file → SyncJob
3. Provider отдаёт нормализованные публикации
4. Diff по `ExternalPublicationId` + `ContentHash`
5. Пакет `schemaVersion=1.0` → `POST Science /api/publications/import`
6. При недоступности Science пакет остаётся для retry

Science base URL: `http://localhost:5083/` (конфиг `Science:BaseUrl`).
