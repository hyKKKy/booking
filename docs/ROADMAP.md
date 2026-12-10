# Roadmap

> Заготовка. Дополняй по мере работы.

## Готово

- Аутентификация (JWT, BCrypt, роли)
- Каталог: отели, типы номеров, комнаты
- Глобальная нормализация входных строк

## В работе

- Сервис бронирования: цена, доступность, создание, отмена, подтверждение (`feature/book-service`)

## Переход на PostgreSQL

1. Заменить пакет `Microsoft.EntityFrameworkCore.SqlServer` на `Npgsql.EntityFrameworkCore.PostgreSQL`, `UseSqlServer` → `UseNpgsql`.
2. Токен конкурентности: `rowversion` (SQL Server) → системная колонка `xmin` (PostgreSQL) для `RoomType` и `Booking`.
3. Нарушение уникального индекса: номера ошибок 2601/2627 → SQLSTATE `23505` (`PostgresException.SqlState`).
4. Удалить миграции SQL Server и создать новую начальную миграцию.
5. Строка подключения из переменных окружения, база — `docker compose up -d db`.

## Дальше

TODO
