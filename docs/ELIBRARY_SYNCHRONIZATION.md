# Синхронизация Elibrary

## Триггеры

- Connect, Manual, FileImport, Scheduled (Weekly/Monthly)

## Алгоритм

1. Проверка сессии провайдера
2. Получение списка публикаций
3. Нормализация + ContentHash
4. New / Changed / Unchanged
5. Доставка пакета в Science
6. Запись SyncHistory

Параллельные sync одного аккаунта запрещены. Interrupted Running → Queued при старте worker.

CAPTCHA / AuthExpired останавливают автосинхронизацию.
