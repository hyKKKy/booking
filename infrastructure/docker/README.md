# Docker

- `backend/Dockerfile`: the API (multi-stage, non-root, port 8080).
- `frontend/Dockerfile`: the Next.js server (standalone output, non-root, port 3000).
- `docker-compose.yml`: backend stack (`db`, `mailpit`, `storage`, `api` behind the `api` profile).
- `docker-compose.frontend.yml`: the web application. Both files share the network `booking-net`.

See "Running in Docker" in the root README.
