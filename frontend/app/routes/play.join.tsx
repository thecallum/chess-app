import { Link, redirect, useLoaderData } from "react-router";
import type { LoaderFunctionArgs } from "react-router";
import { describeJoinError } from "~/sections/setup/describe-join-error";
import { joinGameRequest } from "~/sections/setup/requests/join-game-request";
import { SetupCard } from "~/sections/setup/components/setup-card";

// Client-only route: not in the prerender list.
export function meta() {
  return [{ title: "Join game | Chess" }];
}

// Joins the game named in the link, then sends the player to it.
export async function clientLoader({ params }: LoaderFunctionArgs) {
  try {
    const game = await joinGameRequest(params.code ?? "");
    return redirect(`/play/games/${game.gameId}`);
  } catch (error) {
    return { error: describeJoinError(error) };
  }
}

export default function PlayJoin() {
  const { error } = useLoaderData<typeof clientLoader>();

  return (
    <SetupCard>
      <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">
        Couldn't join the game
      </h1>
      <p role="alert" className="text-sm text-destructive">
        {error}
      </p>
      <Link
        to="/play/setup/play-with-friends"
        className="flex h-12 items-center justify-center rounded-lg border px-4 text-base"
      >
        Play a friend
      </Link>
    </SetupCard>
  );
}
