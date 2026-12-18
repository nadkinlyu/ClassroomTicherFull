# База планирования нагрузки

База `smart_university_schedule_planning`. Строка `ConnectionStrings:SchedulePlanningDatabase`. В `appsettings.json` пароль-заглушка `CHANGE_ME`. Рабочий пароль задаётся User Secrets проекта `SmartUniversity.SchedulePlanning.Api`, идентификатор `b6d1e4a8-7c25-4e91-9f03-2a8c5d7e41b0`.

```sql
CREATE DATABASE smart_university_schedule_planning;
```

```powershell
cd src/SmartUniversity.SchedulePlanning.Api
dotnet user-secrets set "ConnectionStrings:SchedulePlanningDatabase" "Host=localhost;Port=5432;Database=smart_university_schedule_planning;Username=postgres;Password=ВАШ_ПАРОЛЬ"
dotnet ef database update
```

Миграция: `Migrations/20261217163918_InitialCreate`. При старте реляционная база мигрирует, тестовая InMemory создаётся через `EnsureCreated`.

Таблицы:

- `WorkloadImports` — загрузка файла: преподаватель из JWT, фамилия из последнего столбца (если у всех строк одна) или из шапки, должность, год, кафедра, список прочитанных столбцов, число строк.
- `WorkloadRows` — строка дисциплины: семестр, форма, потоки, группы, подгруппы, студенты и часы по столбцам карточки. `TeacherId` копируется из токена. `TeacherName` — фамилия из последнего столбца; если ячейка пустая, фамилия берётся из шапки карточки.
- `PlanSlots` — поставленная пара: вид занятия, день 1–6, номер пары 1–8, длина семестра (17 или 18) и сколько недель реально занято часами.

Внешнего ключа на пользователей Identity нет. Удаление загрузки удаляет её строки и пары.
