# ZS — справочник по репозиторию

Решение .NET (`ZS.sln`, все проекты **net11.0**): домашняя автоматизация, боты, учёт активности VK, видеопоток с камер, парсеры, общая библиотека. Деплой — Docker Compose на Raspberry Pi (образы **linux/arm64**), инфраструктура — `docker-compose.infrastructure.yml`.

## Правило для агентов

**При изменениях проекта кратко фиксируй важные детали проделанной работы в AGENTS.md группы проектов (в каталоге группы), где это действительно важно** (новые зависимости, изменения схемы БД/миграций, порты, breaking changes, неочевидные решения). Не раздувай файлы — только справочные факты.

## Группы проектов

| Группа | Назначение | Тесты |
|---|---|---|
| `Common/` | Общие библиотеки (Result/Fault, расширения, ConnectionAnalyzer, планировщик, ShellLauncher, Postgres-клиент). NuGet 9.0.0 | Unit + Integration |
| `Bot/` | Универсальная платформа ботов: ядро данных, движок команд, клиенты Telegram/VK, демо-бот | Unit + Integration |
| `ChatAdmin/` | Бот-модератор Telegram-чатов (предупреждения/баны). **Залежалый**: ссылается на NuGet 6.x, а не на локальные проекты | Практически пустые |
| `Home/` | Домашняя автоматизация: WebApi, бот, Hangfire/Quartz-задачи, Razor-клиент, AI-агент (SemanticKernel) | Unit (191) |
| `Parsers/` | Парсер метеостанций ESPMeteo (HTML, HttpClient) | Unit |
| `VideoStreaming/` | RTSP → HLS (ffmpeg), просмотр видео/фото в браузере | Нет |
| `Vk/` | Учёт активности пользователей VK (VK API 5.199): Worker + WebApi | Unit (175) + Integration (29) |
| `DataGateway/` | Мёртв: остался только Directory.Packages.props удалённого проекта PhotoVideoViewer (Avalonia), в sln не входит | — |

## Схема зависимостей (ProjectReference)

```
Common/Zs.Common ◄── Common/Zs.Common.Services ◄── Common/Zs.Common.Data.Postgres
   ▲                     ▲      ▲    ▲                    ▲      ▲        ▲
   │                     │      │    │                    │      │        │
Bot.Data          Bot.Services  │  Vk.Worker          Vk.WebApi Home.Application Home.Bot
   ▲                ▲     │     │  Vk.Common          Vk.Data      ▲   ▲   ▲  ▲
   │                │     │     │                              │   │   │  │  │
Bot.Data.PostgreSQL │  Bot.Telegram/Bot.Vk ── DemoBot          │   │   │  │  └─ Home.WebApi.Client
Bot.Data.SQLite ────┘                                              │   │      (NSwag-клиент)
   └────────────────────────────────────────────────────────────────┘   │
                                                                        │
Parsers/Zs.Parser.EspMeteo ◄── Home.WebApi, Home.Jobs.Hangfire        │
Vk/Zs.VkActivity.WebApi.Client ──► Home.Application (единственная межгрупповая связь Home↔Vk, клиент пуст)
VideoStreaming (все 3 проекта) ──► только Zs.Common
```

Ключевое: **Common** зависит от всех, **Home** — самая связная (Bot, Parsers, Vk), **VideoStreaming** — изолирована.

## Инфраструктура (корень)

- `docker-compose.infrastructure.yml` — PostgreSQL (хост-порт **5433**), Kafka+UI, RabbitMQ, Prometheus (9090), Grafana, Portainer, Angie (nginx), node-exporter/cAdvisor, pve-exporter. Данные в `/opt/infrastructure`.
- `docker-compose.home.yml` — web-api **6024** (privileged, pid=host, доступ к железу: /proc /sys /dev /run + smartctl), bot **6022**, jobs-hangfire **6023**, client-app **6021**.
- `docker-compose.vk.yml` — worker (без портов), web-api **6011**. `docker-compose.video-streaming.yml` — rtsp-to-hls (том /opt/videos), web-api **6001**, client-app **6002**. `docker-compose.infra-vpn.yml` — metube (15888).
- Конфиги контейнеров монтируются из `/opt/configs` (Dockerfile: `CMD ["/opt/configs/"]`). БД в compose не поднимаются — PostgreSQL внешний.
- `prometheus.yml` — скрейп Pi5 (192.168.1.104), Pi4 (192.168.1.105), роутер NanoPi (192.168.1.1). `Grafana_MainDashboard.json` — дашборд в репозитории.
- Логирование везде: Serilog → Console + **Seq** (http://192.168.1.104:8500). TZ Europe/Moscow.

## Стек (ключевое)

EF Core 11.0.1 + Npgsql 11.0.0 (+ snake_case через EFCore.NamingConventions), Telegram.Bot 22.10.5.2, VkNet.Extensions.Polling (VK API 5.199), Hangfire 1.8.25 + Hangfire.PostgreSql, Quartz 4.10.1, MediatR 15.0.0, NSwag 14.8.0 (генерация WebApi.Client), SemanticKernel 1.83.0 + Dapper + DbUp (AIAgent.Worker), xUnit 2.9.3 + FluentAssertions 8.12.1 + AutoFixture/NSubstitute/Moq.

## Миграции БД

EF Core Migrations: `Vk/Zs.VkActivity.Data`, `ChatAdmin/.../Data/Migrations` (единственная, EF6-эпоха, 2021), `Home/Zs.Home.ClientApp`, `Home/.../Weather`. DbUp: `Home/Zs.Home.AIAgent.Worker` (плагин Music). В Bot-проектах миграций нет — EnsureCreated/EF Tools.

## Важные предостережения

- ⚠️ **`.env` в репозитории и отслеживается git, содержит секреты** (POSTGRES/GRAFANA/RABBITMQ password и др.) — не копировать и не публиковать.
- Dockhand и Grafana конфликтуют по порту 3000 — задаётся через `GRAFANA_PORT`/`DOCKHAND_PORT` из `.env`.
- В репозитории остались устаревшие ссылки на NuGet 6.0.x/9.0.x — следы миграции с net9; ChatAdmin на этом сломан.
- `Home/Zs.Home.ClientApp` содержит закоммиченные SQLite-файлы (`app.db*`).
- Сборка образов: multi-stage `dotnet/sdk:11.0` → `aspnet:11.0`, buildx под arm64.
- `.agents/skills/fluentassertions` — локальный скилл агента, не код проекта.
