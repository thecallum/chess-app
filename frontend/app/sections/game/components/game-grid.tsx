import type { ReactNode } from "react";
import { defaultBoardTheme } from "../lib/board-themes";

// An 8x8 checkerboard in plain CSS, a8 light. A 2x2 tile of squares repeated 4 times across.
const checkerboard = {
  backgroundImage: `repeating-conic-gradient(${defaultBoardTheme.dark} 0 25%, ${defaultBoardTheme.light} 0 50%)`,
  backgroundSize: "25% 25%",
};

// The game page's layout, shared by the live game and its loading placeholder
// so the page doesn't move when the real content replaces the placeholder.
// It fills the page's height. The board takes whatever the other rows leave,
// so the page never scrolls, however tall the toolbar gets.
export function GameGrid({ children }: { children: ReactNode }) {
  return (
    <div className="mx-auto grid min-h-0 w-full max-w-[calc(100dvh-18rem)] flex-1 grid-rows-[5rem_auto_minmax(0,1fr)] gap-2 sm:max-w-[calc(100dvh-19.5rem)]">
      {children}
    </div>
  );
}

// The grid's last row. The board is the largest square that fits in it. The squares are
// painted behind the board, so they show from the first paint and while the board mounts.
export function BoardSlot({ children }: { children: ReactNode }) {
  return (
    <div className="min-h-0 [container-type:size]">
      <div
        className="relative mx-auto aspect-square w-[min(100cqw,100cqh)]"
        style={checkerboard}
      >
        {children}
      </div>
    </div>
  );
}

// The row of game buttons. Keeps its height when there are none, so the board doesn't move.
export function GameActions({ children }: { children: ReactNode }) {
  return (
    <div
      role="toolbar"
      aria-label="Game actions"
      className="flex min-h-12 flex-wrap items-center justify-between gap-2"
    >
      {children}
    </div>
  );
}
