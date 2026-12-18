# Тестирование Elibrary

Проект: `tests/SmartUniversity.Elibrary.Tests`

- EF InMemory, без PostgreSQL
- Science — `StubScienceDeliveryClient` (без live HTTP)
- eLIBRARY live не вызывается
- JWT подписывается приватным ключом Identity из репозитория

## Прогон

```powershell
dotnet test tests/SmartUniversity.Elibrary.Tests
```

Фактический результат: **14/14 passed**.

Покрыто: connect demo, bad password, CAPTCHA, file import, sync unchanged, Science fail+retry, isolation, disconnect, settings, history, check, health, mock≥50, XML parse.
