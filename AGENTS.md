# AGENTS.md

Instructions for AI coding agents working on Beacon, a self-hostable real-time chat app. The code is named `Messaging_App`; Beacon is the product name. Don't rename either.

Read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. This file only covers what you need on every task.

## Layout

- `Backend/`: ASP.NET Core 10 API and SignalR hub, EF Core, PostgreSQL 17
- `Backend.Tests/`: xUnit v3. `Unit/` needs nothing; `Integration/` starts Postgres with Testcontainers, so Docker must be running
- `Frontend/`: React 19, TypeScript, Vite, Redux Toolkit, Tailwind CSS, shadcn/ui
- `E2E/`: Playwright tests against the full Docker Compose stack
- `deploy/`, `docs/`, `compose.yaml`: server scripts, documentation, the full stack

## Commands

Run the checks for every part you change before you finish.

```sh
# backend, from the repo root
dotnet test
dotnet test --filter-class Backend.Tests.Integration.AuthTests   # one class

# frontend
cd Frontend && npm run lint && npm run build && npm run test:run

# end-to-end
docker compose -f compose.yaml -f E2E/compose.e2e.yaml up -d --build --wait
(cd E2E && npm run lint && npm run typecheck && npm test)
docker compose -f compose.yaml -f E2E/compose.e2e.yaml down --volumes
```

Backend tests run on Microsoft.Testing.Platform: filter with `--filter-class`, `--filter-method` or `--filter-namespace`, not `--filter "FullyQualifiedName~..."`.

## Rules

- **Tests:** new features come with tests. A bug fix comes with a test that fails without the fix.
- **Database:** schema changes are a new numbered file in `Backend/Data/Migrations/`. Never edit an existing migration. The previous release must still work against the new schema: see [docs/database-migrations.md](docs/database-migrations.md).
- **Dependencies:** don't add packages or services unless the issue says so. If a package changes, commit the updated lock file (`packages.lock.json` or `package-lock.json`).
- **Scope:** change only what the task needs. No unrelated refactors, reformatting or renames.
- **Images:** don't create, replace or delete icons, favicons or images unless asked.

## Conventions

Formatting (indentation, line endings, final newlines) follows `.editorconfig`. In C#, `var` is a build warning.

- **C#:**
  - explicit types, never `var`;
  - descriptive lambda parameter names (`member => member.userID`, not `x => x.userID`);
  - response DTOs are named `…Result` and live in plural feature folders such as `Models/DTOs/Servers/`, with a matching `<Using>` in the csproj.
- **API routes:** plural nouns (`/servers/{id}/members`), `PATCH` for partial updates.
- **SQL:** `VARCHAR(n)` with a sensible limit, not `TEXT`.
- **Comments:** only where the code doesn't explain itself.
- **shadcn/ui:** `npx shadcn add` writes to `Frontend/@/components/ui/` and imports `cn` from `'cn'`. Move the file to `Frontend/src/components/ui/` and import `cn` from `@/lib/utils`.

## Pull requests

- The title is the squash commit on `main`: start with a verb, e.g. "Fix unread count after leaving a server".
- Fill in the pull request template, including **AI use**: tick that AI tools were used and name them.
