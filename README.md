# Booking Platform

Система бронирования отеля с динамическим ценообразованием. Портфолио-проект на C# / ASP.NET Core.

## Возможности

- Каталог: отели, типы номеров, комнаты (управляет админ, справочники читаются публично)
- Аутентификация по JWT, роли `Admin` и `RegularUser`
- Бронирование по **типу** номера; конкретная комната назначается при заселении
- Доступность считается по ночам, цена — сумма по ночам (переопределение цены на дату или базовая цена)
- Защита от овербукинга через optimistic concurrency

## Стек

- ASP.NET Core Web API (.NET 9), EF Core
- База данных: SQL Server (LocalDB) сейчас, переход на PostgreSQL запланирован — см. [docs/ROADMAP.md](docs/ROADMAP.md)
- JWT + BCrypt, OpenAPI + Swagger UI

## Структура репозитория

```
backend/                 бэкенд: BookingPlatform.sln, src/booking — Web API
frontend/                клиентское приложение (будет)
infrastructure/          Docker и скрипты базы данных
docs/                    PRD, архитектура, БД, API, бизнес-правила, безопасность, тесты, roadmap
docker-compose.yml       локальная инфраструктура
```

## Запуск бэкенда

```bash
cd backend/src/booking
dotnet user-secrets set "Jwt:Key" "<длинный-случайный-ключ>"
dotnet ef database update
dotnet run
```

Swagger UI открывается по адресу из `Properties/launchSettings.json`.

## Локальная инфраструктура

```bash
cp .env.example .env
docker compose up -d db
```

## Документация

Подробности — в папке [docs/](docs/).
