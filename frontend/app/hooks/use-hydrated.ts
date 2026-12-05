import { useSyncExternalStore } from "react";

const subscribe = () => () => {};

// False in pre-rendered HTML and until React has hydrated, then true. Use it to
// disable controls that only work once the page's JavaScript is running.
export function useHydrated() {
  return useSyncExternalStore(
    subscribe,
    () => true,
    () => false,
  );
}
