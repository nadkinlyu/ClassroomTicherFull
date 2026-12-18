# Архитектура DocumentImport

DocumentImport — отдельный ASP.NET Core сервис в том же решении. Он принимает файл расписания, извлекает таблицы, сопоставляет строки с профилем преподавателя и по явной команде отправляет только подтверждённые занятия в Schedule.

Identity и Schedule этим сервисом не изменяются. Очередь — таблица `ImportJobs` и `BackgroundService`. Отдельных брокеров нет.

## Проекты

| Путь | Роль |
|---|---|
| `src/SmartUniversity.DocumentImport.Api` | HTTP API, чтение файлов, разбор, фоновая обработка |
| `tests/SmartUniversity.DocumentImport.Tests` | Проверка разбора и HTTP на EF InMemory |
| `src/SmartUniversity.Mobile/Modules/DocumentImport` | Экраны внутри существующего MAUI-приложения |

Порт HTTP: **5082**. Профиль `https` добавляет **7082**. Порты 5080 и 5081 заняты Identity и Schedule.

## Поток

1. Клиент загружает файл: `POST /api/documents/upload`. Сервис считает SHA-256 и сверяет сигнатуру с расширением.
2. `POST /api/import/start` читает профиль Identity (`GET api/profile`) по JWT вызывающего и снимок настроек Schedule. JWT в задание не записывается. Если профиль недоступен, задание не создаётся (`503`). Если Schedule недоступен, задание всё равно ставится в очередь, а предупреждение сохраняется в `ContextWarning`.
3. `ImportJobWorker` забирает статус `Pending`, переводит в `Running` и вызывает `ImportProcessor`.
4. Процессор выбирает читатель DOCX или XLSX и разбирает постоянный бланк сессии.
5. Строки другого преподавателя (`TeacherMatch = None` при непустом ФИО) отбрасываются. Остальные сохраняются со статусом распознавания.
6. Преподаватель правит, подтверждает и вызывает `POST /api/import/send`. В Schedule уходит только подтверждённый набор.

Повторный запуск API возвращает зависшие `Running` в `Pending` (`ImportQueue.RecoverAsync`).

## Читатели

Принимаются только DOCX и XLSX. PDF, фотографии, сканы, Tesseract и DOC через LibreOffice в рабочий путь не входят: такие файлы отклоняются при загрузке.

| Формат | Класс | Что получается |
|---|---|---|
| DOCX | `DocxDocumentReader` | Таблица с объединёнными ячейками |
| XLSX | `XlsxDocumentReader` | Та же модель: строки, столбцы, текст объединённой ячейки наследуется |

Оба читателя отдают `DocumentContent` с таблицами. Дальше работает один и тот же набор шаблонов.

## Безопасность

JWT проверяется публичным ключом Identity (`Keys/jwt-public.pem`, издатель `SmartUniversity.Identity`, аудитория `SmartUniversity`, `KeyId` `smart-university-identity`). Запросы документов и заданий фильтруются по `UserId` из `NameIdentifier`, затем `sub`. Чужой документ отвечает `404`. `GET /health` анонимный. Ошибки клиента — Problem Details.

Swagger включается в среде Development.
