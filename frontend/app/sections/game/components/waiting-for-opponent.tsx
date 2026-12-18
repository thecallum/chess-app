import { useState } from "react";
import { Button } from "~/components/ui/button";
import type { Game } from "~/lib/api";
import { buildInviteLink } from "../lib/build-invite-link";
import { MenuDialog } from "./menu-dialog";

export function WaitingForOpponent({
  game,
  onAbort,
}: {
  game: Game;
  onAbort: () => void;
}) {
  const [copied, setCopied] = useState<"code" | "link">();

  async function copy(kind: "code" | "link") {
    const text =
      kind === "code"
        ? game.code
        : buildInviteLink(window.location.origin, game.code);
    try {
      await navigator.clipboard.writeText(text);
      setCopied(kind);
      setTimeout(() => setCopied(undefined), 2000);
    } catch {
      // Clipboard unavailable: the code is still shown for manual copying.
    }
  }

  return (
    <MenuDialog labelledBy="waiting">
      <h1 id="waiting" className="text-2xl font-semibold tracking-tight">
        Waiting for your opponent
        <span aria-hidden className="animate-pulse">
          …
        </span>
      </h1>
      <p className="text-sm text-muted-foreground">
        Share the link or the code with a friend. They open the link, or enter
        the code on the start page, to join. You will play as {game.colour}. The
        code is valid for 24 hours.
      </p>
      <input
        readOnly
        value={game.code}
        aria-label="Invite code"
        onFocus={(e) => e.currentTarget.select()}
        className="h-12 w-full rounded-lg border bg-background px-3 text-center font-mono text-base tracking-widest"
      />
      <Button
        type="button"
        size="lg"
        className="h-12 w-full"
        onClick={() => void copy("link")}
      >
        {copied === "link" ? "Copied" : "Copy invite link"}
      </Button>
      <Button
        type="button"
        variant="outline"
        size="lg"
        className="h-12 w-full"
        onClick={() => void copy("code")}
      >
        {copied === "code" ? "Copied" : "Copy code"}
      </Button>
      <Button
        type="button"
        variant="outline"
        size="lg"
        className="h-12 w-full"
        onClick={onAbort}
      >
        Abort game
      </Button>
    </MenuDialog>
  );
}
