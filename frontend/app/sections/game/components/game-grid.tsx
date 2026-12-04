import type { ReactNode } from "react";

// The game page's layout, shared by the live game and its loading placeholder
// so the page doesn't move when the real content replaces the placeholder.
export function GameGrid({ children }: { children: ReactNode }) {
  return (
    <div className="mx-auto grid w-full max-w-[calc(100dvh-18rem)] grid-rows-[5rem_auto_auto] gap-2 sm:max-w-[calc(100dvh-19.5rem)]">
      {children}
    </div>
  );
}
