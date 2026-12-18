import { MyGamesList } from "~/sections/my-games/components/my-games-list";
import { SetupCard } from "~/sections/setup/components/setup-card";

export function meta() {
  return [{ title: "Your games | Chess" }];
}

export default function PlayGames() {
  return (
    <SetupCard>
      <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">
        Your games
      </h1>
      <MyGamesList />
    </SetupCard>
  );
}
