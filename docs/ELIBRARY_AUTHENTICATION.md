# Авторизация Elibrary

## Smart University JWT

- RS256, публичный ключ `Keys/jwt-public.pem` (копия Identity)
- Issuer `SmartUniversity.Identity`, Audience `SmartUniversity`
- TeacherId = `ClaimTypes.NameIdentifier` / `sub`

## Учётные данные eLIBRARY

- Пароль (при согласии) — ASP.NET Data Protection → `EncryptedCredentials`
- Сессия — `AuthSessions.EncryptedSessionData`
- Ключи Data Protection в таблице `DataProtectionKeys`
- При отключении аккаунта секреты очищаются / сессии revoke

Логины и пароли в исходный код и логи не пишутся. В `appsettings.json` пароль БД — `CHANGE_ME`.
