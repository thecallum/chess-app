import { ChessBoard } from "./chess-board";
import { GameGrid } from "./game-grid";

export const emptyBoard = "8/8/8/8/8/8/8/8 w - - 0 1";

// Shown while the game loads: the live game's layout with an empty board.
export function GameSkeleton() {
  return (
    <GameGrid>
      <div />
      <div className="flex flex-col gap-2">
        <div className="grid grid-cols-2 gap-2">
          <div className="h-12" />
          <div className="h-12" />
        </div>
        <div className="min-h-12" />
      </div>
      <div className="relative aspect-square w-full">
        <ChessBoard
          title="Loading game"
          gameState={emptyBoard}
          boardIsActiveForPlayer={false}
          onMove={() => {}}
        />
      </div>
    </GameGrid>
  );
}
