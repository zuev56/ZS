# Bot — платформа ботов

Универсальная платформа для ботов: разные мессенджеры + разные БД. Стек: net11.0, EF Core 11.0.1, Nullable enable. Библиотеки публикуются как NuGet (9.0.0).

## Проекты

- **Zs.Bot.Data** (→ Zs.Common) — ядро: абстрактный `BotContext<TContext>` (DbSet Chat/User/Message, автопроставление CreatedAt/UpdatedAt), модели (Chat, User, Message, MessageAction, Role, DbEntity), репозитории + `CommonRepository`, `IMessageDataStorage`/`MessageDataDbStorage`, DSL запросов (`IQueryFactory`, условия, RawData — сырые данные мессенджера в JSONB). snake_case через EFCore.NamingConventions. `InternalsVisibleTo` для тест-проектов.
- **Zs.Bot.Data.PostgreSQL** (→ Bot.Data) — `PostgreSqlBotContext` (+ Factory для `dotnet ef`), `QueryFactory`, `DbClient`, DI-расширения. **Миграций нет** — EnsureCreated/EF Tools.
- **Zs.Bot.Data.SQLite** (→ Bot.Data) — аналог на Microsoft.EntityFrameworkCore.Sqlite.
- **Zs.Bot.Services** (→ Bot.Data + Common.Services) — «движок»: парсинг команд (`BotCommand.Parse`, поддержка `/command@botname`), `CommandManager`, конвейер обработки сообщений (`PipelineStep`: LogMessageData → SaveMessageData → HandleCommand), интерфейс **`IBotClient`** — точка расширения для новых мессенджеров.
- **Zs.Bot.Telegram** (→ Bot.Services) — `IBotClient` поверх Telegram.Bot 22.10.5.2 (long polling, AllowedUpdates=Message, лимит 4096 символов).
- **Zs.Bot.Vk** (→ Bot.Services) — `IBotClient` поверх VkNet.Extensions.Polling 0.1.3. **Черновик**: `SendMessageAsync(text, chat)` — `NotImplementedException`, работает только отправка пользователю. Тестов нет.
- **Zs.DemoBot** (→ Bot.Data.SQLite + Bot.Telegram) — демонстрация платформы: Worker, pipeline logger → save → AuthorizationStep (по `PrivilegedUserRawIds`) → команды. Settings: BotToken, BotName, OwnerChatRawId, PrivilegedUserRawIds, CliPath. При старте `EnsureCreatedAsync()`.

## Связи

Home.Bot переиспользует Bot.Telegram, Bot.Vk, Bot.Data.PostgreSQL. ChatAdmin ссылается на Bot только через устаревшие NuGet-пакеты 6.x (см. ChatAdmin/AGENTS.md).

## Тесты

- `Zs.Bot.Data.UnitTests` — CommonRepository (EF InMemory, NSubstitute, AutoFixture).
- `Zs.Bot.Services.UnitTests` — BotCommand, CommandManager, MessageDataDbStorage.
- `Zs.Bot.Data.PostgreSQL.IntegrationTests` / `.SQLite.IntegrationTests` — **PostgreSQL-тесты требуют реальную БД** (connection string в appsettings.json); SQLite самодостаточен (локальный файл).
- `Zs.Bot.Telegram.IntegrationTests` — требует реальный токен в appsettings.json.
