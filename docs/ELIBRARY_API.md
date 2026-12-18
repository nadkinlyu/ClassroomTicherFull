# REST API Elibrary

База: `http://localhost:5085`. Все методы кроме `/health` требуют JWT.

| HTTP | Маршрут | Назначение |
|---|---|---|
| POST | /api/elibrary/connect | Подключение |
| GET | /api/elibrary/account | Аккаунт |
| DELETE | /api/elibrary/account | Отключение |
| POST | /api/elibrary/check | Проверка |
| GET | /api/elibrary/author | Автор |
| GET | /api/elibrary/metrics | Показатели |
| POST | /api/elibrary/sync | Запуск sync |
| GET | /api/elibrary/sync/{id} | Статус |
| GET | /api/elibrary/history | История |
| GET/PUT | /api/elibrary/settings | Настройки |
| POST | /api/elibrary/import-file | Импорт файла |
| GET | /api/elibrary/deliveries | Доставки |
| POST | /api/elibrary/deliveries/{id}/retry | Повтор |
| GET | /health | Health |

Ошибки — ProblemDetails. Пароли и cookies в ответах не возвращаются. TeacherId из JWT, не из тела.
