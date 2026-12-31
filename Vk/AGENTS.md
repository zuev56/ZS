# Vk — учёт активности пользователей VK (VkActivityService)

`Vk/README.md` практически пуст — этот файл основной справочник. Стек: net11.0, EF Core + Npgsql, VK API 5.199.

## Проекты

- **Zs.VkActivity.Data** (→ Common/Zs.Common) — EF Core/Npgsql + встроенные SQL-скрипты (Privileges, StoredFunctions, Views), папка `Migrations`.
- **Zs.VkActivity.Common** (→ VkActivity.Data) — `UserManager`, `VkIntegration` (VK API v5.199, AccessToken, интервалы опроса активности 30 сек).
- **Zs.VkActivity.Worker** (→ Common.Services + Common + Data) — периодический сбор активности; `Hosting.WindowsServices` — умеет работать как служба Windows. Плюс ConnectionAnalyzer (пинг yandex/vk/google).
- **Zs.VkActivity.WebApi** (→ Common.Data.Postgres + Common.Services + Common + Data) — REST: ActivityLog, HealthCheck, ListUsers, Settings, Users; NSwag + Swashbuckle. Порт **6011**.
- **Zs.VkActivity.WebApi.Client** — клиент, сгенерированный NSwag из OpenAPI WebApi (`ClientWebApi.cs`, namespace `Zs.VkActivity.WebApi`: `IActivityLogClient`/`IUsersClient` + DTO). ⚠️ Используется Home.Application (Features/VkUsers); таргет перегенерации в csproj отсутствует — клиент обновляется вручную через `client.nswag` + `open_api_spec.json`.

## Связи

Home.Application → Zs.VkActivity.WebApi.Client (единственная межгрупповая связь Home↔Vk).

## Тесты

Единственная группа с полным набором: `WebApi.UnitTests`, `WebApi.IntegrationTests`, `Worker.UnitTests`, `Worker.IntegrationTests` (xUnit 2.9.3, Moq 4.21.0, FluentAssertions 8.12.1, EF InMemory).

Юнит-проекты (без внешних сервисов, `dotnet test Vk/<Проект>` — зелёные):

- `Zs.VkActivity.Worker.UnitTests` (72, из них 3 Skip) — ActivityLogger, UserManager (InMemory + Moq), Mapper, VkIntegration (валидация аргументов); тесты Common/Data лежат здесь же (`Data/`): User, UsersRepository, ActivityLogItemsRepository, BaseRepository, VkActivityContextFactory.
- `Zs.VkActivity.WebApi.UnitTests` (104, из них 8 Skip) — ActivityAnalyzer (Moq, не InMemory: `FindLastUsersActivityAsync` — сырой SQL `WITH RECURSIVE`), Mapper, модели, JsonBooleanConverter, ApiExceptionFilter, все 5 контроллеров (прямая инициализация с моками).

Конвенция skipped-тестов: тесты, документирующие известные баги, помечаются `[Fact(Skip = "Баг: ...")]` (или `[Theory(Skip = ...)]`) и содержат assertion на ПРАВИЛЬНОЕ (ожидаемое) поведение — баги видны в тест-отчёте как skipped с причиной, а при исправлении боевого кода достаточно снять Skip и тест должен позеленеть. Тесты, где баг попутен легитимной логике (сортировка/онлайн/closing в ActivityAnalyzer, FaultException-механизм контроллеров, User.Equals, проброс fault), остаются зелёными characterization-тестами с комментариями.

Интеграционные проекты (без PostgreSQL/VK-токена проходят с ранним выходом — динамического Skip в xUnit 2.x нет):

- `Zs.VkActivity.Worker.IntegrationTests` (14, из них 1 явный Skip) — TestBase: guard'ы `InfrastructureAvailable` (PostgreSQL из appsettings.json, порт 5632) и `VkAvailable` (пустой AccessToken).
- `Zs.VkActivity.WebApi.IntegrationTests` (15) — TestServer-хост с реальными контроллерами/маршрутами/[ServiceFilter(ApiExceptionFilter)]/прод-JSON-опциями (camelCase + JsonStringEnumConverter); `IActivityAnalyzer`/`IUserManager` — моки. Program.cs намеренно не используется (поднимает реальный Npgsql с EnsureCreated-циклом).

InternalsVisibleTo в Program.cs Worker/WebApi и в StubFactory тест-проектов исправлены на реальные имена сборок (`Zs.VkActivity.*`).

Известные баги/особенности, зафиксированные тестами (боевой код не менялся):

- `ActivityAnalyzer.GetTimeOnPlatforms` использует `TimeSpan.Seconds` (0..59) вместо `TotalSeconds` — активность ≥ 1 часа теряется в `ActivitySec` (влияет на сортировку в `GetUsersWithActivityAsync`).
- `ArgumentNullException.ThrowIfNull(nameof(x))` — no-op (проверяется имя параметра, а не объект): в Mapper (WebApi и Common) вместо ArgumentNullException возникает NullReferenceException.
- `DetailedActivity.Url` берёт id из поля `"id"` внутри `RawData`, а не из `User.Id`; невалидный JSON → JsonException, отсутствие поля → KeyNotFoundException.
- `JsonBooleanConverter.Write` — мёртвый код: сразу `NotImplementedException` (не зарегистрирован в проде, комментарий в Program.cs: "Can't setup in tests").
- Контроллеры при неуспешном Result читают `.Value`, который бросает `FaultException` (спасает только `ApiExceptionFilter` → 500 с JSON Fault).
- `HealthCheckController` в ветке GET требует реальной PostgreSQL (`DbInfoService.GetInfoAsync`) — не покрыт юнит-тестами; покрыт только HEAD.
- `UsersRepository.UpdateRangeAsync` (конкретный класс) требует явный CancellationToken (дефолта нет, хотя в интерфейсе есть) и всегда возвращает Success (результат `saved` игнорируется).
- `BaseRepository.UpdateAsync/UpdateRangeAsync<TId>` бросают `NotImplementedException` синхронно.
- `User.Equals` сравнивает Id + FirstName + LastName + RawData (не даты/Status).
- `GetUsersWithActivityAsync` при падении `GetUsersAsync` возвращает его fault (`GetUsersError`); собственный `GetUsersWithActivityError` — только при падении следующих вызовов репозиториев.
- `VkIntegration` sealed с внутренним HttpClient — мокируется только валидация аргументов.

## Деплой

`docker-compose.vk.yml`: vk-activity.worker (без портов), vk-activity.web-api (6011). Образы linux/arm64, PostgreSQL внешний.
