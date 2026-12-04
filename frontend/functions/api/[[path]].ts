const API_ORIGIN = "https://chess-api.thecallum.com";

// Forwards every /api request to the backend, so the browser only ever talks to
// this host and the guest cookie stays same-origin. Also carries the hub's
// WebSocket upgrade.
export const onRequest = ({ request }: { request: Request }) => {
  const { pathname, search } = new URL(request.url);
  return fetch(new Request(API_ORIGIN + pathname + search, request));
};
