import type { Config } from "@react-router/dev/config";

export default {
  // No server-side rendering at runtime. The app is static files.
  ssr: false,
  // Every route without a dynamic segment is rendered to static HTML at build time, then
  // hydrated. /play/join/:code is client-only and gets the SPA fallback shell, through the
  // rules in public/_redirects. Keep those rules narrow: Cloudflare checks _redirects before
  // looking for files, so a broad one would hide the pre-rendered pages.
  // The game route has an id, so it is rendered once with a placeholder id. public/_redirects
  // serves that file for every /play/games/:gameId. It is the same route the browser matches,
  // so the page hydrates cleanly.
  prerender: ({ getStaticPaths }) => [...getStaticPaths(), "/play/games/shell"],
} satisfies Config;
