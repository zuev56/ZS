# ChatAdmin — бот-модератор Telegram-чатов

**Zs.ChatAdmin.Bot** (SDK Web, exe) — учёт сообщений пользователей, предупреждения и баны в групповых чатах Telegram.

## Логика (MessageProcessor)

После 100 сообщений в чате за день включается индивидуальный учёт (лимит 30); на 25-м — предупреждение + запись в таблицу Ban; при достижении лимита — бан на 3 часа. Своя EF-модель `ChatAdminContext` (Accounting, AuxiliaryWord, Ban, Notification) поверх `PostgreSqlBotContext` (ConfigureEntities/SeedData), UseSerialColumns.

## ⚠️ Залежалый проект (важно)

- Ссылается на **NuGet-пакеты 6.x, а не на локальные проекты**: `Zs.Bot.Data.PostgreSQL 6.0.6`, `Zs.Bot.Messenger.Telegram 6.0.1` (старое имя), `Zs.Common.Services 6.0.6`.
- EF Core Design/Tools 6.0.3 при TFM net11.0, Nullable disable.
- Код использует устаревшие API (IConnectionAnalyser, Zs.Bot.Data.Enums), которых в текущем коде репозитория нет.
- При обновлении Bot-платформы этот проект надо либо мигрировать на ProjectReference, либо признать мёртвым.

## БД и тесты

- Единственная миграция: `Data/Migrations/20211024071806_InitialChatAdminContext` (эпоха EF 6.0.3, в Up() вставляются доп. SQL-скрипты).
- `Zs.ChatAdmin.Bot.IntegrationTests` — фактически пустые (заглушочный `TODO_Test1.cs`).
- Логирование: Serilog → Console + Seq; IScheduler/IConnectionAnalyzer из Zs.Common.Services.
