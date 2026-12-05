import {
  type RouteConfig,
  index,
  layout,
  route,
} from "@react-router/dev/routes";

export default [
  // Animated background shared by these pages.
  layout("routes/board-background.tsx", [
    // Pre-rendered to static HTML (see react-router.config.ts).
    index("routes/home.tsx"),
    // Client-only.
    route("play/setup", "routes/play.setup.tsx"),
    route(
      "play/setup/play-with-friends",
      "routes/play.setup.play-with-friends.tsx",
    ),
    route("play/join/:code", "routes/play.join.tsx"),
  ]),
  route("play/games/:gameId", "routes/play.game.tsx"),
  // The same page at a fixed URL, only so the build can pre-render its loading layout.
  // public/_redirects serves that file for every /play/games/:gameId.
  route("play/game-shell", "routes/play.game.tsx", { id: "play.game-shell" }),
] satisfies RouteConfig;
