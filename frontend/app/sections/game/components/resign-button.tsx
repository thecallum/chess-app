import { useState } from "react";
import { Button } from "~/components/ui/button";
import { MenuDialog } from "./menu-dialog";

// Asks to confirm before resigning, so a stray tap can't end the game.
export function ResignButton({ onResign }: { onResign: () => void }) {
  const [confirming, setConfirming] = useState(false);

  return (
    <>
      <Button
        size="lg"
        className="h-12 px-4"
        onClick={() => setConfirming(true)}
      >
        Resign
      </Button>
      {confirming && (
        <MenuDialog labelledBy="resign" onDismiss={() => setConfirming(false)}>
          <h2 id="resign" className="text-2xl font-semibold tracking-tight">
            Resign game?
          </h2>
          <p className="text-sm text-muted-foreground">
            Your opponent will win.
          </p>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              setConfirming(false);
              onResign();
            }}
          >
            Resign
          </Button>
          <Button
            variant="outline"
            size="lg"
            className="h-12 w-full"
            onClick={() => setConfirming(false)}
          >
            Cancel
          </Button>
        </MenuDialog>
      )}
    </>
  );
}
