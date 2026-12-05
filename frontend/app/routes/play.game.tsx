import { GameLoader } from "~/sections/game/game-loader";

// Its loading state is pre-rendered at /play/games/shell and served for every game URL.
export function meta() {
  return [{ title: "Game | Chess" }];
}

export default function PlayGame() {
  return (
    <main className="mx-auto flex max-w-5xl flex-col gap-6 px-4 py-4 sm:gap-8 sm:px-6 sm:py-6">
      <GameLoader />
    </main>
  );
}
