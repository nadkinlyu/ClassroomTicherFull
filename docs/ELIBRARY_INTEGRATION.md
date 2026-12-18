# Интеграция Elibrary ↔ Science

Контракт: `docs/SCIENCE_IMPORT_CONTRACT.md`.

```http
POST /api/publications/import
```

Пакет: `schemaVersion=1.0`, `source=eLibrary`, устойчивый `importBatchId`.

`teacherId` в теле не обязателен: Science берёт преподавателя из JWT. Elibrary передаёт тот же Bearer-токен пользователя.

Повтор того же `importBatchId` идемпотентен на стороне Science. При недоступности Science пакет хранится в `DeliveryBatches` и повторяется worker'ом / `POST .../retry`.
