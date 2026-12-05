import { ChessBoard } from "./chess-board";
import { DrawControls } from "./draw-controls";
import { BoardSlot, GameActions, GameGrid } from "./game-grid";
import { GameTimer } from "./game-timer";
import { ResignButton } from "./resign-button";

export const emptyBoard = "8/8/8/8/8/8/8/8 w - - 0 1";

const noop = () => {};

// Shown while the game loads: the live game's layout with the buttons, clocks and
// an empty board already in place, so nothing moves when the game arrives.
export function GameSkeleton() {
  return (
    <GameGrid>
      <header className="flex flex-col justify-center gap-1 text-center">
        <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">…</h1>
      </header>
      <div className="flex flex-col gap-2">
        <GameTimer state={undefined} colour="white" onTimeUp={noop} />
        <GameActions>
          {/* A disabled fieldset disables every button inside it. */}
          <fieldset disabled className="contents">
            <ResignButton onResign={noop} />
            <DrawControls
              canOffer
              canWithdraw={false}
              canRespond={false}
              wasDeclined={false}
              onOffer={noop}
              onWithdraw={noop}
              onAccept={noop}
              onReject={noop}
            />
          </fieldset>
        </GameActions>
      </div>
      <BoardSlot>
        <ChessBoard
          title="Loading game"
          gameState={emptyBoard}
          boardIsActiveForPlayer={false}
          onMove={noop}
        />
      </BoardSlot>
    </GameGrid>
  );
}
