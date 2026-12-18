# База данных Elibrary

БД: `smart_university_elibrary`

| Таблица | Назначение |
|---|---|
| ExternalAccounts | Подключённые аккаунты |
| AuthorProfiles | AuthorID / SPIN / ФИО |
| AuthSessions | Зашифрованные сессии |
| SyncSettings | Автосинхронизация |
| SyncJobs | Задания |
| ImportedPublications | Промежуточные публикации |
| SyncHistory | История |
| DeliveryBatches | Пакеты в Science |
| AuthorMetrics | Наукометрия снимками |
| DataProtectionKeys | Ключи ASP.NET Data Protection |

Миграция: `src/SmartUniversity.Elibrary.Api/Migrations/*_InitialCreate.cs`.

Применение: `dotnet ef database update --project src/SmartUniversity.Elibrary.Api` после настройки пароля PostgreSQL.
