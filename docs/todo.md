# V1 To-do

Built from [v1-project-notes.md](v1-project-notes.md) and [architecture.md](architecture.md). Ordered so each step leaves something working. Library names are candidates, not decisions.

## 1. Frontend libraries (next)
Decide and add only what the next steps need:
- [ ] Chess board UI (drag and drop, legal-move hints)
- [ ] Client-side chess rules, for move hints only (the server stays the authority)
- [ ] Real-time client (SignalR client if the backend uses SignalR)
- [ ] Styling approach
- [ ] Frontend tests (Vitest and Testing Library, or similar)

## 2. Backend foundations
- [ ] Decide the real-time library (SignalR) and the chess rules library
- [ ] Postgres access and migrations (decide EF Core or alternatives), wire up the compose connection string
- [x] Guest session: a random GUID in an HttpOnly cookie, issued by its own request, never replaced if present
- [x] Cross-site protections: SameSite cookie, custom header on HTTP endpoints, Origin check on hub requests
- [x] Structured logging with game id and player id: JSON console outside development, game events logged in `GameHub` and `GamesController`, viewed with Dozzle (see the logging decision in [architecture.md](architecture.md))

## 3. Walking skeleton: create and join a game
- [ ] Data: `games` and `moves` tables
- [x] HTTP: create a game (colour choice, invite code) and join by code, with errors for invalid, expired and full (in-memory store for now, Postgres still to do)
- [x] Frontend: homepage, start page (play a friend, disabled online and AI placeholders), waiting screen with the code (scaffolded, no requests yet)
- [ ] Game channel: join over WebSocket, receive current state, "opponent joined" event (the host's waiting screen needs a refresh until this is done)

## 4. Playing a game
- [ ] Move flow: client sends move and move number, server validates and commits in one transaction, then notifies the opponent
- [ ] Rejections make the client resync from the server
- [ ] Board UI with turn indicator, move log, step back and forward through history
- [ ] Clocks from stored timestamps, started after the first move
- [ ] Reconnect and refresh: rejoin and receive state and history
- [ ] End states: checkmate, stalemate, threefold repetition, fifty-move rule, insufficient material
- [ ] Result popup with rematch or leave

## 5. Time and cleanup
- [x] Reject moves after the clock has run out
- [ ] Shared timeout logic: one place that checks the clock of the player to move and times them out. Used by `SendMove`, the timeout claim and the scheduler
- [ ] Timeout claim over the socket: `ClaimTimeout(gameId)` on `GameHub`, backed by a use case
  - [ ] The server checks the clock itself and never trusts the client's
  - [ ] Either player can claim. Safe to receive twice: when both clients claim, the second gets the current state, not an error
  - [ ] If the time hasn't run out yet, resend the state so the client's clock corrects itself
  - [ ] Frontend: when the clock of the player to move reaches 0, claim once and retry after a short delay if the game is still in progress
- [ ] Timeout scheduler: a hosted `BackgroundService` on a `PeriodicTimer`, every 5 minutes (configurable), using `TimeProvider`
  - [ ] Gateway query for in-progress games whose clock has run out, filtered in SQL
  - [ ] End each game with the optimistic save (skip it if a move or claim got there first) and notify the players
  - [ ] A DI scope per run. Log a failure on one game and carry on with the rest
- [x] Cleanup of games that never started: part of the daily `GameCleanupJob` (with timeouts), ends games in `WaitingForOpponent` or `WaitingForFirstMove` that are more than 24 hours old
  - [x] Mark them completed with a new `Abandoned` result and no winner (no migration, the result is a string). Rows are kept
  - [x] Notify anyone still connected
- [x] Abort: the host can cancel a game before an opponent joins (`GameHub.AbortGame`, result `Abandoned`, no winner). After an opponent joins, a player resigns instead. There is no separate `Aborted` result
- [ ] Update [architecture.md](architecture.md): the timeout claim, the scheduler intervals and the new results

## 6. Extras in scope (later PRs)
- [ ] Resign
- [x] Invite link: `/play/join/:code` joins and redirects, copy-link button on the waiting screen
- [ ] Draw offers (`game_draw_offer`, one pending at a time). Backend done, frontend to do
- [ ] Rematch (`game_rematch_offer`)
- [ ] Sound and browser notification on your turn
- [ ] Basic in-game chat (listed as out of scope in [architecture.md](architecture.md), so update that when it's built)
- [ ] Replay: step back and forward through the move history in the game UI

## Parked: block joining the queue while in an active game
- [ ] Reject `JoinQueue` with `already_in_game` if the player has an active game (see the queue decision in [architecture.md](architecture.md)). Do these first:
  - [x] Automatic cleanup of abandoned games (section 5), so a stuck game can't lock a player out of the queue
  - [ ] A way for a player to view the games they're already in

## 7. Quality and hosting
- [ ] Tests for use cases and the move flow, with the SignalR client mocked
- [ ] Verify the assumptions listed in the notes (row-lock behaviour, WebSocket support on the host, remote database latency)
- [ ] Choose a host and deploy the Docker image, with Postgres hosted separately
- [x] Log viewing on the Droplet: Dozzle behind an SSH tunnel and log rotation on every container (see [deploy-droplet.md](deploy-droplet.md))
- [ ] Optional: ship logs to a hosted service with OpenTelemetry (Axiom is the likely choice) if history or search is needed
- [ ] Keep [architecture.md](architecture.md) up to date as decisions change

## Open questions to settle early
- What triggers "game started"? (leaning: the second player being seated)
- Invite code format and when it stops working
- Can one session be in more than one active game?
- Colours on rematch, and whether offers expire
- Rank the quality attributes
