# Common — общие библиотеки

Базовые компоненты для всех групп. Публикуются как NuGet-пакеты (Version 9.0.0, TFM net11.0, PackageId = имя проекта, репозитории-«дочки» на GitHub zuev56).

## Проекты

- **Zs.Common** — модели (`Result`, `Fault`, `HealthStatus`, `DateTimeRange`), расширения (String/DateTime/TimeSpan/Long/Enumerable/Configuration/Logger/HostBuilder/Startup), исключения, абстракции `IDbClient`/`DbClientBase`. Зависимости: только Microsoft.Extensions.* 11.0.1.
- **Zs.Common.Services** (→ Zs.Common) — `ConnectionAnalyzer` (проверка доступности, прокси), `Http/Request`, планировщик (`IScheduler`/`Scheduler`/`Job`/`ProgramJob`/`SqlJob`), `ShellLauncher` + коды сбоев, `DelayedLogger`.
- **Zs.Common.Data.Postgres** (→ Zs.Common) — Npgsql 11.0.0, `DbInfoService`.

## Связи

Зависят от Common практически все проекты репозитория: Bot.Data, Parsers, Vk.Data, VideoStreaming (все 3); Common.Services — Bot.Services, Vk.Worker, Vk.WebApi, Home.Application; Common.Data.Postgres — Vk.WebApi, Home.Bot.

## Тесты

- `Zs.Common.UnitTests` (197 тестов), `Zs.Common.Services.UnitTests` (52 теста) — юнит-тесты публичного API библиотек.
- `Zs.Common.Services.IntegrationTests` (5 тестов) — интеграционные:
  - `ConnectionAnalyserTests` — статус ждёт поллингом `CurrentStatus` с таймаутом, без фиксированных пауз.
  - `DbInfoServiceTests` — требует реальный PostgreSQL: строка подключения из переменной окружения `POSTGRES_CONNECTION_STRING`, схема — `POSTGRES_SCHEMA` (по умолчанию `public`). Если переменная не задана, тест делает ранний выход с пометкой `SKIPPED:` в выводе (в xunit 2.x нет динамического Skip).
  - `appsettings.json` с секциями `ConnectionAnalyzer:Urls` и `ShellLauncher:*Path` обязателен (копируется в output).
- Фейки пишутся вручную и переиспользуются внутри своих проектов: `FakeLogger`/`FakeLoggerFactory`, `FakeDb` (в `Zs.Common.UnitTests`), `FakeHttpMessageHandler`/`FakeHttpClientFactory` (в `Zs.Common.Services.UnitTests`). Moq не добавлять; существующие ссылки на Moq 4.21.0 в IntegrationTests (`AddMockLogger`) не трогать.
- Приватные члены `Zs.Common.Services` тестируются через рефлексию: `InternalsVisibleTo("UnitTests")` в csproj не совпадает с именем сборки тестов (`Zs.Common.Services.UnitTests`).
- FluentAssertions 8: для единственного элемента использовать `.Which`, не `.Subject`.

## Известные баги и особенности (код библиотек не менялся)

Политика подсветки багов: тесты на баги утверждают КОРРЕКТНОЕ поведение и помечены `[Fact/Theory(Skip = "БАГ: ...")]` с комментарием «Ожидаемое исправление». После исправления бага достаточно снять Skip — тест позеленеет. Активные (не пропущенные) тесты описывают только корректное поведение или осознанные особенности API (опечатка `"occured"`, `SplitIntoParts("")` → `[""]`, отсутствие таймаута у `ShellLauncher`, `GetAppliedConfigurationFileNames` возвращает имена).

### Zs.Common

- `(Fault)null` → `Result<T>` получается **успехом** (null-фейд трактуется как «ошибок нет»).
- `SplitIntoParts("")` → `[""]` (один пустой элемент).
- `ReplaceEmojiWithX` использует `\p{Cs}` (суррогаты) — эмодзи заменяется на два `"[x]"`.
- `BytesAmountToSizeString(0)` → `IndexOutOfRangeException`; отрицательные значения → `"-1 Bytes"`, `"-1024 Bytes"`.
- `ReadToJsonAsync`: `DBNull` в первой колонке обрывает чтение, в остальных колонках → `""`.
- .NET 9+ насыщающее преобразование double→int (NaN→0, -Infinity→int.MinValue): `ToUnixEpoch` после 2038 → `int.MaxValue`.
- `GetAppliedConfigurationFileNames` возвращает только **имена** файлов: `FileConfigurationSource.ResolveFileProvider` подменяет абсолютный путь именем файла.
- Опечатка `"occured"` в дефолтных сообщениях `Fault` — часть API, не исправлять без согласования.

### Zs.Common.Services

- `ConnectionAnalyzer`: `Stop()` до `Start()` → `NullReferenceException` (поле `_timer` инициализируется только в `Start()`); конструктор бросает `ArgumentException` **без** `ParamName`; `GetClearHostAddress` для адреса с протоколом сохраняет порт/путь (отбрасывание порта срабатывает только если `"://"` отсутствует).
- `JobBase.ExecuteAsync` — **синхронный** метод: finally-блок сбрасывает `IsRunning` и увеличивает `Counter` сразу после возврата `AfterExecution()`, не дожидаясь её завершения. Защита от повторного входа срабатывает только при синхронном реентери изнутри `AfterExecution()`.
- `JobBase.ExecuteAsync` при холостом шаге (`_idleStepsCount > 0`) делает ранний `return`, но finally-блок всё равно выполняется: `Counter` инкрементируется и `LastRunUtcDate` обновляется, хотя тело задачи не выполнялось.
- `JobBase` при `Period = Zero`: `NextRunUtcDate = LastRunUtcDate = DateTime.MaxValue`, `Period = TimeSpan.MaxValue`, бросается `ArgumentException`; но finally-блок переполняет `DateTime` → итоговое `ArgumentOutOfRangeException` замещает исходное, `IsRunning` навсегда остаётся `true`, `Counter = 0`.
- `ProgramJob` не перехватывает исключения метода — они всплывают из `ExecuteAsync` (в отличие от `SqlJob`, который возвращает `Fail` с кодом `SqlJobExecutionError`).
- `ShellLauncher.RunAsync`: таймаута нет; порядок проверок — отмена → `File.Exists(shell)` → пустая команда; stderr → `Fail` с кодом `Unknown` и текстом, содержащим `ShellPath`/`Arguments`; у `Faults.ShellNotFound` ключ контекста — `"path"`.
- `DelayedLogger.SetupLogMessage` повторно НЕ обновляет интервал (`AddOrUpdate (_, value) => value` сохраняет первое значение); сводки пишутся через `CreateLogger(Type)` — расширение `LoggerFactoryExtensions` (.NET 11), внутри зовущее `CreateLogger(type.Name)`; `*IfNeed`-гейты требуют включённых уровней логгера.
- Опечатка `"occured"` в тексте сводки `DelayedLogger` — часть API.

### .NET 11 (проверено на практике)

- `ILoggerFactory` в net11.0 наследует `IDisposable` — фейки обязаны реализовывать `Dispose()` и `AddProvider()`.
- `DbColumn` — свойства с protected-set (не абстрактные классы); `DbDataReader.GetColumnSchemaAsync` → `Task<ReadOnlyCollection<DbColumn>>`.
- `DbConnection.CreateDbCommand`/`BeginDbTransaction`, `DbCommand.CreateDbParameter`/`ExecuteDbDataReader(Async)` — protected.