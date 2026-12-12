# Architecture

```
browser ──cookies──▶ web (Next.js, frontend/) ──Bearer token──▶ API (ASP.NET Core) ──▶ PostgreSQL
                                                                 ▲
                                             payment provider ───┘ signed webhooks
```

- **API** — one project, `backend/src/booking`: controllers, services, domain rules, EF Core.
- **Web** — server-rendered pages; the browser never calls the API ([ADR 0005](adr/0005-web-app-backend-for-frontend.md)).
- Decisions are recorded in [adr/](adr/).

Planned: splitting the API into modules.
