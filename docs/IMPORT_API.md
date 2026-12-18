# HTTP API DocumentImport

Базовый адрес: `http://localhost:5082`. Swagger в Development: `http://localhost:5082/swagger`. Проверка: `GET /health` без токена, тело `{"status":"ok"}`.

Остальные маршруты требуют `Authorization: Bearer`. Пустой пользователь — `401`. Чужой или удалённый ресурс — Problem Details `404`.

## Документы

| Метод | Путь | Ответ |
|---|---|---|
| `POST` | `/api/documents/upload` | `201` карточка. Поле формы `file` |
| `GET` | `/api/documents` | Список своих документов |
| `GET` | `/api/documents/{id}` | Одна карточка |
| `DELETE` | `/api/documents/{id}` | `204`, мягкое удаление и удаление файла |

Повтор того же SHA-256 у того же пользователя: `409` Problem Details, в расширениях `documentId`, `latestJobId`, `sha256`. Новый файл при этом удаляется. Другой пользователь тот же байтовый файл загружает отдельно.

Отклоняются пустой файл, несовпадение расширения и сигнатуры, повреждённый ZIP, размер больше `MaxFileBytes` (20 МБ).

## Импорт

| Метод | Путь | Назначение |
|---|---|---|
| `POST` | `/api/import/start` | `202`, новое задание `Pending` |
| `GET` | `/api/import/status/{id}` | Статус и счётчики |
| `GET` | `/api/import/result/{id}` | Строки и предупреждения |
| `PUT` | `/api/import/result/{id}` | Правка. Для `Sent` создаётся новая ревизия `201` |
| `POST` | `/api/import/validate/{id}` | Пересчёт статусов |
| `POST` | `/api/import/confirm/{id}` | Подтверждение выбранных или всех `Recognized` |
| `POST` | `/api/import/send/{id}` | Отправка в Schedule. Недоступен — `503` и статус `SendFailed` |
| `POST` | `/api/import/retry/{id}` | Новое задание по тому же файлу и снимку |
| `GET` | `/api/import/history` | Свои задания |
| `GET` | `/api/import/templates` | Активные шаблоны |
| `GET` / `PUT` | `/api/import/spellings` | Псевдонимы и однофамильцы |

Тело `start`: `documentId`, необязательные `templateType`, `periodFrom`, `periodTo`, `aliases`, `namesakes`.

Статусы задания: `Pending`, `Running`, `Ready`, `Failed`, `Sent`, `SendFailed`.

Статусы строки: `Recognized`, `NeedsReview`, `Error`.

Этапы, которые пишет процессор: «Определение формата», «Извлечение текста», «Анализ таблиц», «Поиск преподавателя», «Проверка результатов». Проценты выполнения не вычисляются. Принимается шаблон `FacultySession`.
