# Architecture Summary

A short, bulleted summary of the architecture. The working notes and reasoning live in [v1-project-notes.md](v1-project-notes.md). They may drift apart. Update this one when a decision changes.

Last updated: 2026-12-05

## Purpose and scope (v1)
- A multiplayer web chess app: standard rules, two players, guests only.
- Goal: learn to work with AI and make good architecture decisions. Outcome: a working, cheaply hosted product with a written record of the choices.
- In: invite-code games, matchmaking queue (play online), one time control (10 minutes per player), resign, draw offers, rematch, sound and browser notification on your turn.
- Out: AI opponent, accounts, chat, spectating, replays, email or text notifications, presence tracking.

## Quality attributes (ranked)
Ranking not yet confirmed. Current list:
- Cheap to host
- Hosting-provider agnostic (ideally)
- Low latency
- Well tested
- Architecture documented
- Extendable (mainly code architecture)

## Components
- **Browser:** React app, rendered client-side. UI and light client logic only.
- **API instance:** one project laid out as `Controllers/` (HTTP, thin), `UseCases/` (application logic), `Gateways/` (storage and other outside systems, behind interfaces) and `Models/` (domain types). HTTP endpoints, WebSocket game channels and the scheduler service. Validates moves and writes state. One instance in v1. Controllers receive use cases as interfaces through constructor injection, so they can be tested against fakes.
- **Scheduler:** a hosted background service inside the API process (not a separate project). Ends timed-out games, cleans up never-started games and matches players waiting in the queue. Safe because v1 runs exactly one API instance.
- **Postgres:** all durable state, hosted separately from the app.
- **Backplane (later):** managed Redis or similar, to carry events between API instances.
- **Hosting:** the frontend is static files on Cloudflare Pages (`chess.thecallum.com`). A Pages Function ([frontend/functions/api/[[path]].ts](../frontend/functions/api/[[path]].ts)) forwards `/api/*` to the API, so the browser stays same-origin: the guest cookie and the CSRF header design need no CORS. The API runs as one Docker image on a DigitalOcean Droplet behind Caddy, which handles HTTPS (`chess-api.thecallum.com`). Postgres is Neon. GitHub Actions builds the image, pushes it to ghcr.io and deploys it over SSH. See [deploy-droplet.md](deploy-droplet.md). API responses depend on the guest cookie, so the API sends `Cache-Control: no-store` on every response, and Cloudflare must not be set to cache `/api/*`.

## Data
- **games:** colours, owner, clients, board state, last move time, time remaining per player, state (never started, in progress, finished), result, invite code, created time.
- **moves:** history of each move with number and time, for rewinds and replays.
- **queue_entry:** one row per waiting player: an increasing id (gives join order) and the player id (unique, so a player can't queue twice).
- **game_draw_offer:** many per game, one pending at a time.
- **game_rematch_offer:** one per game.
- Identity is a random GUID in an HttpOnly cookie, referenced by the game rows.
- **Invite code:** 6 characters from an unambiguous alphabet (no 0/O/1/I/L), case-insensitive, valid for 24 hours. Games are stored in Postgres through EF Core (Npgsql) behind `IGamesGateway`, and migrations are applied at startup. Gateway tests run against a throwaway Postgres via Testcontainers, so they need Docker running.

## Key flows
- **Create and join:** session cookie issued by a separate request, then HTTP create returns a code, the opponent joins by code over HTTP (or by opening the invite link `/play/join/:code`, a client-only route whose `clientLoader` joins and redirects to the game), both join the game channel over the socket and receive the current state.
- **Move:** the client sends the move and its move number. In one transaction the server checks turn, move number, game state and clock, validates the move, writes the move and the game, then notifies the opponent.
- **Rejection:** any rejection makes the client resync from the server.
- **Timeout:** the scheduler finds in-progress games where last move time plus time left is in the past, ends them and notifies players.
- **Stale games:** the same cleanup job ends games still in `WaitingForOpponent` or `WaitingForFirstMove` more than 24 hours after they were created. They complete with result `Abandoned` and no winner (a string column, so no migration), and anyone connected is notified. The save only succeeds if the game is still waiting, so a join or move at the same moment wins.
- **Resignation:** either player can resign at any time while the game is active, on either turn. `GameHub.Resign` completes the game with result `Resignation` and sends both players the final `GameState`. It saves only the result, so a move made at the same moment is not overwritten.
- **Abort:** the host can end a game that is still in `WaitingForOpponent` with `GameHub.AbortGame`. It completes with result `Abandoned` and no winner, the same as the stale cleanup. The save only succeeds if the game is still waiting, so an opponent joining at the same moment wins. Once an opponent has joined, a player resigns instead.
- **My games:** `GET /api/games` returns up to 20 of the player's games that aren't completed (including ones waiting for an opponent), newest first, as summaries (no board state): id, colour, status, result, winner, whether it's their turn, created and completed times. Completed and abandoned games are not listed. The `games` table has an index on each player column for this and for the queue's active-game check.
- **Reconnect or refresh:** rejoin the channel, receive state and history.
- **Draw offer:** its own table, with at most one pending offer per game (a partial unique index). `GameHub` has `OfferDraw`, `AcceptDraw`, `RejectDraw` and `WithdrawDraw`. Every change is sent as a `GameState` with a `drawOffer` of `{ offeredBy, status }`, where status is `offered`, `rejected` or `withdrawn`. Accepting completes the game with result `DrawByAgreement`. Any move closes a pending offer: rejected if the opponent moved, withdrawn if the offerer did. The clock is never paused.
- **Matchmaking queue:** its own hub, `QueueHub` at `/api/hubs/queue`. The client connects, receives `QueueUpdated` with the number of players waiting, then calls `JoinQueue` or `LeaveQueue`. The hub rejects a join if the player is already queued (`already_queued`) or already in an active game (`already_in_game`, see the queue decision). A disconnect removes the player's row. Every five seconds the scheduler checks an in-memory set of waiting player ids (`QueuePresence`, a singleton updated by the join, leave and match use cases) and the match use case returns early unless two or more are waiting, so an idle queue doesn't query the database and wake Neon. When it runs it reads the queue oldest first and takes players two at a time. For each pair, one transaction deletes both rows and creates the game (colours random), and rolls back unless exactly two rows were deleted, so a player who just left is never matched. After the commit it sends `MatchFound` (the game id) to both players and `QueueUpdated` to everyone. A pair is skipped if a player has left, and the other player waits for the next run. An unexpected error on one pair is logged and that pair is skipped, so one bad pair can't stop the rest of the queue. The queue is emptied when the API starts, since no connections survive a restart.
- **Rematch:** separate table, one pending offer.
- **Restart:** connections drop, clients reconnect and refetch. Stored state is safe because a move and the game update commit together.

## Decisions
One entry each: what was chosen, why, what was rejected, and what would make me revisit it.

- **Server is the authority.**
  - Why: tamper-resistant, one source of truth, clocks and results decided in one place.
  - Rejected: client-authoritative play.
  - Revisit: if move round-trip latency is unacceptable on real networks.
- **State in Postgres, stateless API processes.**
  - Why: resilient to restarts, allows more instances later.
  - Rejected: holding game state in process memory, and Redis as the main store (extra complexity).
  - Revisit: if traffic outgrows Postgres.
- **Clocks are timestamps, started after the first move.**
  - Why: no per-game timers, nothing depends on open sockets, and a restart can't lose a running clock.
  - Rejected: server timers per game.
  - Revisit: if clock accuracy under lag becomes a complaint.
- **The scheduler runs inside the API process, as a hosted service.** (Changed 2026-11-21: was a separate process.)
  - Why: a separate process would need a SignalR backplane to notify players, which is complexity v1 doesn't need. With one API instance there is one scheduler and no competition for the same work. It can take on queue matching later.
  - Rejected: a separate scheduler project and process (needs the backplane), and clients asking the server about timeouts as the only trigger.
  - Implementation: Coravel (added 2026-11-30). Jobs live in `Scheduler/` and use `PreventOverlapping`, so a run still going when the next is due makes that next run skip. The cleanup job (`GameCleanupJob`, which ends timed out games and then stale games) runs daily (at midnight UTC), because frequent runs kept the Neon database from sleeping; a game that has timed out is ended when a client next looks at it.
  - Revisit: when a second API instance is needed. Then the scheduler must be split out or made safe to run on several instances, along with the backplane.
- **WebSockets for the game, HTTP for before and after.**
  - Why: the socket suits pushed events and low latency, while HTTP gives clear replies and errors for create and join.
  - Rejected: everything over the socket.
  - Implementation: a SignalR hub at `/api/hubs/game` (`GameHub`), wrapped on the client by `app/lib/game-hub.ts`.
  - Revisit: if the split causes awkward flows.
- **One API instance in v1, backplane later.**
  - Why: simplest to build, designed so more instances are possible.
  - Rejected: building for multiple instances now.
  - Revisit: when a second instance is needed for capacity or zero-downtime deploys.
- **Guest identity as a random GUID in an HttpOnly cookie, issued by its own request.**
  - Why: keeps identity separate from the socket handshake, so accounts can be added later.
  - Rejected: issuing it inside create or join.
  - Revisit: when accounts are added.
- **No presence tracking in v1.**
  - Why: it adds a feature (ending games sooner), not correctness, and the clock ends every game with a running clock.
  - Rejected: Memcached, Redis or a Postgres `last_seen` for presence, for now.
  - Revisit: if people game the matchmaking queue. The queue itself ships without presence (see the queue decision below).
- **Matchmaking queue: a table, a hub and the scheduler.** (Changed 2026-12-05: was deferred.)
  - Why: simplest design that avoids most of the concurrency. One in-process scheduler does all the matching, and a delete count of exactly two decides whether a match stands, so no row locks are needed.
  - Presence: none. A queue row is removed when its hub connection closes. A dropped network is noticed by SignalR's keepalive, so a ghost row can last about 30 seconds. A restart empties the queue. There is no `last_seen` column or heartbeat.
  - Accepted: a player with two tabs open has one row, so closing either tab removes it. A `MatchFound` can be lost if the connection drops at the moment of the match, and the client then finds the game by checking for an active game when it reconnects.
  - Blocked: a player can't join the queue while in an active game, so they can't be matched into several at once. The use case checks `HasActiveGameAsync(playerId)` on `IGamesGateway` (both players seated, not completed: `WaitingForFirstMove` or `InProgress`) and the hub answers `already_in_game`. A game still in `WaitingForOpponent` doesn't block, since it's an unclaimed invite. Invite games are not restricted. A stuck game blocks the queue until it ends: by resigning, a timeout, or cleanup after 24 hours. Accepted: the check and the queue add aren't atomic, so two tabs can race. Not yet handled: a queued player who joins an invite game before being matched can still get a second game. Still to do: a way for a player to see their games.
  - Rejected: a polling queue with row locks, a status column (`waiting` and `pending`), and a `last_seen` heartbeat.
  - Revisit: when ghost games become a real complaint, or when a second API instance is needed (the scheduler then needs to be single, or use `FOR UPDATE SKIP LOCKED`).
- **Draw and rematch offers in their own tables.**
  - Why: keeps the game table simple.
  - Rejected: extra columns on the game.
  - Revisit: if offer rules get complicated.
- **Cross-site protections.**
  - Chosen: SameSite cookie, Origin check on every hub request (exact match against `AllowedOrigins` config; a missing Origin is refused), and a custom header on the HTTP endpoints.
  - Why: CORS doesn't apply to WebSockets and cookies ride along on requests.
- **Logging: the built-in `ILogger`, JSON on the console, viewed with Dozzle.** (Added 2026-12-18.)
  - Why: v1 runs one container on a small Droplet, so logs only need to go to stdout where Docker keeps them. Outside development `AddJsonConsole()` writes one JSON object per line, so ids are fields and not text to parse. `GameHub` logs when a game ends (`Game {GameId} ended: {Result}, winner {WinningPlayerId}`, which covers resignation, abort, an accepted draw, checkmate and the rest) and when a draw is offered. `GamesController` logs game created and joined, and the matchmaker logs each pair. Rejections (access denied, game not active and so on) are normal client mistakes, so they log at Debug. Moves are not logged, as they are the highest-volume event. EF Core's SQL command log is set to Warning.
  - Viewing: Docker keeps three 10 MB log files per container. A Dozzle container (read-only Docker socket) shows them live. It listens on the Droplet's loopback only and is opened through an SSH tunnel, as it has no login of its own. See [deploy-droplet.md](deploy-droplet.md).
  - Rejected: a log collector container (Grafana Alloy needs about 100 to 200 MB of RAM, and any collector is one more service to run), Seq (too heavy for the Droplet), and Datadog (cost).
  - Limits: history is lost when a container is recreated, which includes every deploy. A timeout ended through `ConfirmGameEnd` doesn't log a game-ended line, because that use case returns the game even when another request ended it first.
  - Revisit: when history or search is needed. The likely step is sending logs from the API with OpenTelemetry (OTLP) to a hosted service such as Axiom (free plan: 500 GB a month, 30 days retention, to verify). It needs three NuGet packages, no extra container, and the JSON console stays as a fallback.
- **Testing by contract with the SignalR client mocked.**
  - Why: keeps tests simple and fast.
  - Revisit: if timing or wiring bugs show up that mocks hide.

## Deferred to a later version
- **Presence tracking.** An "opponent disconnected" label, a grace period, and ending abandoned games sooner. The leaning is a service behind an interface, with Memcached to try, and a heartbeat plus event design.
- Accounts, AI opponent, chat, spectating, replays, email or text notifications, rankings.

## Constraints and assumptions
- Cheap hosting, ideally a VPS running a Docker image. Postgres hosted separately.
- Prefer C#, React, Python or Node.
- Assumed and to verify:
  - Postgres makes a second writer wait for a row lock by default.
  - The host supports long-lived WebSocket connections.
  - A remote database's latency, and any idle suspension, are acceptable.
  - One API instance is enough for v1.

## Open questions
- Backend language and real-time library (SignalR implies C#).
- What triggers "game started"? Leaning: the second player being seated.
- Can one session be in more than one active game?
- The invite code format and when it stops working.
- Colours on rematch, and whether offers expire.
- Is the scheduler part of the first walking skeleton, and how often does it run?
- A browser with the old app meeting a new server after a deploy.
- The message protocol.
- The ranking of the quality attributes.
