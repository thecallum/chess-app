# Chess App

A multiplayer web chess app (v1: guests, invite-code games, one time control). Architecture lives in [docs/architecture.md](docs/architecture.md), with working notes in [docs/v1-project-notes.md](docs/v1-project-notes.md). Update the architecture summary when a decision changes.

## Working rules

- **Never commit.** Do not run `git commit`. The user always commits their own changes. Leave work in the working tree. Creating branches is fine. (Enforced in `.claude/settings.json`.)
- **Plan first.** Present a plan and wait for approval before creating or editing project files, unless the user explicitly says to go ahead.
- **Backend first, then frontend.** For a new feature, build the backend first and add an empty test file (just the class, no test methods) for each new unit that needs one. Once the backend is done, do the same for the frontend. The user decides what gets tested and writes the tests.

## Stack

- **Backend:** .NET 10 (`backend/`): `ChessApp.Api` (one project: `Controllers/` for HTTP, `UseCases/` for application logic, `Gateways/` for storage and other outside systems, `Models/` for domain types, plus WebSockets and the timeout/cleanup scheduler as a hosted service), plus tests. v1 is a single API instance, so no SignalR backplane and no separate scheduler process.
- **Frontend:** React + TypeScript with Vite and React Router framework mode (`frontend/`). Entirely client-side, with no SSR server. Some routes are pre-rendered to static HTML and hydrated (`ssr: false` plus a `prerender` list). Others are client-only and use the SPA fallback.
- **Local dev and deployment:** Docker and Docker Compose. Postgres is hosted separately in production.

## UI rules

- **Mobile first.** All UI is designed for small screens first, then enhanced for larger ones. In Tailwind, write the base classes for mobile and add `sm:`, `md:` and `lg:` prefixes to adapt upward. Don't write desktop styles and then override them for mobile (no `max-*:` breakpoints for layout). Touch targets must be comfortably tappable.

## Principles

- The server is the authority for state, rules and clocks. Clients send move intents.
- Designed for, not built for: v1 runs one API instance, but nothing should prevent more.
- Wrap third-party libraries behind our own interfaces only at seams likely to change (transport, state, rules engine).
- Don't add libraries (EF Core, SignalR, Coravel and so on) until a feature needs them.
