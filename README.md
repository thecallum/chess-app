# Chess App

A multiplayer web chess app. Play a friend with an invite code, or join the queue and get matched with a stranger. No sign-up needed.

**Live site:** https://chess.thecallum.com

<table>
  <tr>
    <td align="center"><img src="docs/images/homepage.png" alt="Homepage" width="280"><br>Homepage</td>
    <td align="center"><img src="docs/images/game-queue.png" alt="Waiting in the matchmaking queue" width="280"><br>Matchmaking queue</td>
    <td align="center"><img src="docs/images/waiting-for-opponent.png" alt="Waiting for an opponent to join with an invite code" width="280"><br>Waiting for an opponent</td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/game-in-progress.png" alt="A game in progress" width="280"><br>Game in progress</td>
    <td align="center"><img src="docs/images/completed-game.png" alt="A completed game" width="280"><br>Completed game</td>
    <td></td>
  </tr>
</table>

## Why I built this

I wanted to get better at working with AI, so I built a whole project with it, with the focus on system architecture rather than just writing code. A chess app seemed like the right level of complexity: simple rules everyone knows, but real-time play, clocks and matchmaking make the architecture interesting.

I started by defining the system architecture and how the app would work, and wrote the decisions down as I went. The result is a working app that anyone can use, and that costs very little to run.

## Features

- Play a friend: create a game, share the invite code or link, and the opponent joins
- Play online: a matchmaking queue pairs waiting players
- Guest play: identity is a random ID in an HttpOnly cookie, so there are no accounts
- Standard chess rules, enforced by the server, with a 10 minutes per player clock
- Resign, offer and accept draws, abort a game before an opponent joins
- Move history, reconnect and refresh without losing the game
- Games nobody started, and games that time out, are ended automatically
- A list of your unfinished games
- Mobile-first layout

**Not in v1:** accounts, AI opponent, chat, spectating, replays, rematch, notifications, presence tracking.

## Architecture

![System architecture: browser, Cloudflare Pages, Caddy, the .NET API and Neon Postgres](docs/images/architecture-diagram.png)

The browser only talks to one origin, so the guest cookie and CSRF protections need no CORS. Inside the API:

![API architecture: controllers, hubs and the scheduler calling use cases, which use Postgres, the chess engine and the SignalR notifier](docs/images/architecture-diagram-view.png)

### How a game runs

A game is a single entity in the database. It stores who is playing, whose turn it is, the board state, how much time each player has left, and the state of the game. When a player makes a move, the server validates it, updates the game and pushes the new state to both clients. The clients only send move intents, so the server is the authority.

**Clocks.** The tricky part was timers. We store how much time each player has left, but how does the server know when a game has ended because someone ran out? The simplest solution is for the client to ask the server whether the game is over. Both clients ask, in case one has left, and the server checks the clock itself. That keeps things simple and avoids a timer per game. But it doesn't cover both players disconnecting, because then nobody asks. For that I use a background service. It looks for active games where the player to move has run out of time, and completes them. It currently runs once every 24 hours, since frequent runs kept the database awake. For a production app I would run it much more often.

**Matchmaking.** The queue works on a similar principle. The clients can't ask whether they have a match, because you'd have to deal with complex concurrency issues, like two players being matched into two different games at once. Having a single background service do all the matching avoids that. Every few seconds it lists the players in the queue and takes them two at a time. For each pair, a transaction removes both from the queue and creates the game. If that fails, the pair stays in the queue and the service moves on to the next pair.

### Key decisions

**Backend and real-time.** I went with .NET and SignalR. I'd heard good things about SignalR, and it let me stick with a stack I already know. Using WebSockets for the game was the obvious choice, so it didn't take much thought.

**Frontend.** I used React because I'm familiar with it and it has the most library options. I could have gone with Next.js or another React framework, but there's not much benefit to rendering anything on the server in this app, so client-side JavaScript made sense. I still wanted it to load fast, so I used Vite with React Router, which can pre-render pages to static HTML and then hydrate them once the JavaScript loads. It's hosted on Cloudflare Pages, which caches heavily, so pages load very quickly. Even the chess board loads as a pre-rendered version and fills in once the game state arrives.

**Scaling.** I want the backend to be able to scale to high traffic in theory, even though it runs on one instance today. SignalR supports this with a backplane, which lets an API instance send a message to a client connected to a different instance. The background services (checking for expired games, matching the queue) are the simplest way to do frequent background work, and they could move onto their own instance if traffic grew.

**Database.** I use Neon because it has a cheap tier. The queue matching ran every 5 seconds, which stopped Neon from ever going to sleep and used up my free allowance too quickly. I fixed this by keeping the queue state in memory on the server, so the job only queries the database when two or more players are waiting. This wouldn't work across multiple instances, but at that point I wouldn't be trying to avoid spending any money on infrastructure.

**Hosting.** The API runs on a DigitalOcean Droplet. It's simple: GitHub Actions builds the image and pushes it to GHCR, then the server pulls it. It has worked perfectly for what I need. To keep the cost of future projects low, I plan to move to a larger VPS and run several applications on it.

## Tech stack

| Area | Choice |
|---|---|
| Backend | .NET 10, ASP.NET Core, SignalR (WebSockets), EF Core with Npgsql, Coravel (scheduler), Gera.Chess (rules) |
| Frontend | React 19, TypeScript, Vite, React Router (framework mode, static output), Tailwind CSS 4, shadcn/ui, TanStack Query, chess.js and react-chessboard |
| Database | PostgreSQL (Neon in production) |
| Hosting | Cloudflare Pages (frontend), DigitalOcean Droplet with Docker and Caddy (API) |
| Logging | `ILogger` with JSON on the console, viewed with Dozzle |
| CI/CD | GitHub Actions, images on ghcr.io |

## Testing and CI/CD

- **Backend:** xUnit unit tests, plus gateway tests against a throwaway Postgres with Testcontainers (Docker must be running)
- **Frontend:** Vitest and Testing Library for components, hooks and routes
- **End to end:** Playwright against the production API image and a real Postgres, both started with Docker Compose

One workflow, [pipeline.yml](.github/workflows/pipeline.yml), runs on every push:

1. Backend tests, frontend lint, typecheck and tests, and the e2e suite
2. On `main` only, and only if all of those pass: build and push the API image, deploy it to the Droplet over SSH, check `/api/session` responds, and deploy the frontend to Cloudflare Pages

See [docs/deploy-droplet.md](docs/deploy-droplet.md) for the server setup, logs and rollbacks.

## Running it locally

Prerequisites: Docker, Node with pnpm, and the .NET 10 SDK if you want to run the backend natively.

**Development** (hot reload for the frontend):

```bash
make -C backend dev-detached     # API and Postgres in Docker, API on http://localhost:5080
cd frontend && pnpm install && pnpm dev     # http://localhost:5001, proxies /api to the API
```

**Everything in Docker** needs a database, so use the dev stack above and run `pnpm build && pnpm preview` for a production build of the frontend (http://localhost:5002).

**Tests:**

```bash
cd backend && dotnet test                 # needs Docker for the Postgres tests
cd frontend && pnpm test                  # unit and component tests
cd frontend && pnpm e2e                   # starts the e2e stack, then runs Playwright
cd frontend && pnpm e2e:down              # stop the e2e stack afterwards
```

More commands are in [backend/README.md](backend/README.md) and [frontend/README.md](frontend/README.md).

## What's next

<!-- Your words: what you left out on purpose and what you'd do next. -->
