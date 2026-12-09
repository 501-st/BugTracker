# BugTrack

## Local development

Run from the workspace root. Start PostgreSQL with `docker compose up -d postgres`. For a new local database, apply the migrations with `dotnet ef` before starting the API:

```powershell
dotnet ef database update --project .\BugTracker.Persistence --startup-project .\BugTracker.Api -- --environment Development
dotnet run --project .\BugTracker.Api --launch-profile http
```

Start the frontend in another terminal:

```powershell
corepack yarn --cwd frontend install
corepack yarn --cwd frontend start
```

Open [http://127.0.0.1:3000](http://127.0.0.1:3000). Vite forwards relative `/api` requests to `http://localhost:5000`, so the browser can use the API session cookie. Set `BUGTRACKER_API_URL` before starting Vite to use a different API address.

An administrator can create users and projects, add software, and assign project roles. To check the ticket workflow, sign in as a tester on a project with at least one software item and use **Создать тикет**. A team lead can assign the ticket and add it to the fix plan. The assigned developer sees it in **Мои задачи** and records the merge request and release version when marking it fixed. A tester or team lead can then review, return, or close it.

## Checks

From `frontend`, run `corepack yarn lint`, `corepack yarn format:check`, and `corepack yarn build`. Use `corepack yarn format` to apply Prettier.
