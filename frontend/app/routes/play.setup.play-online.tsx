import { Link } from "react-router";
import { PlayOnlineForm } from "~/sections/queue/components/play-online-form";
import { SetupCard } from "~/sections/setup/components/setup-card";

// Client-only route: not in the prerender list.
export function meta() {
  return [{ title: "Play online | Chess" }];
}

export default function PlayOnline() {
  return (
    <SetupCard fullHeight={false}>
      <Link
        to="/play/setup"
        className="-mx-2 w-fit px-2 py-2 text-sm text-muted-foreground hover:underline"
      >
        ← Back
      </Link>
      <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">
        Play online
      </h1>
      <PlayOnlineForm />
    </SetupCard>
  );
}
