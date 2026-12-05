import { useState } from "react";
import { Button } from "~/components/ui/button";
import { MenuDialog } from "./menu-dialog";

type View = "closed" | "menu" | "resign" | "draw-offer";

// The game actions behind one button, for small screens.
export function GameMenu({
  canResign,
  canOffer,
  canWithdraw,
  canRespond,
  onResign,
  onOffer,
  onWithdraw,
  onAccept,
  onReject,
}: {
  canResign: boolean;
  canOffer: boolean;
  canWithdraw: boolean;
  canRespond: boolean;
  onResign: () => void;
  onOffer: () => void;
  onWithdraw: () => void;
  onAccept: () => void;
  onReject: () => void;
}) {
  const [view, setView] = useState<View>("closed");

  const hasActions = canResign || canOffer || canWithdraw || canRespond;
  if (!hasActions) return null;

  // The offer was closed (withdrawn, or a move rejected it), so its dialog goes too.
  if (!canRespond && view === "draw-offer") setView("closed");

  const close = () => setView("closed");

  return (
    <>
      <Button
        variant="outline"
        className="h-10 px-4 min-[550px]:hidden"
        onClick={() => setView("menu")}
      >
        Menu
      </Button>
      {canRespond && (
        <Button
          className="h-10 basis-full px-4 min-[550px]:hidden"
          onClick={() => setView("draw-offer")}
        >
          View offer
        </Button>
      )}
      {canWithdraw && (
        <p
          role="status"
          className="basis-full text-sm text-muted-foreground min-[550px]:hidden"
        >
          You proposed a draw
        </p>
      )}
      {view === "menu" && (
        <MenuDialog labelledBy="game-menu" onDismiss={close}>
          <h2 id="game-menu" className="text-2xl font-semibold tracking-tight">
            Game menu
          </h2>
          {canOffer && (
            <Button
              size="lg"
              className="h-12 w-full"
              onClick={() => {
                close();
                onOffer();
              }}
            >
              Propose a draw
            </Button>
          )}
          {canWithdraw && (
            <Button
              size="lg"
              className="h-12 w-full"
              onClick={() => {
                close();
                onWithdraw();
              }}
            >
              Withdraw draw offer
            </Button>
          )}
          {canResign && (
            <Button
              size="lg"
              className="h-12 w-full"
              onClick={() => setView("resign")}
            >
              Resign
            </Button>
          )}
          <Button
            variant="outline"
            size="lg"
            className="h-12 w-full"
            onClick={close}
          >
            Close
          </Button>
        </MenuDialog>
      )}
      {view === "resign" && (
        <MenuDialog labelledBy="menu-resign" onDismiss={close}>
          <h2
            id="menu-resign"
            className="text-2xl font-semibold tracking-tight"
          >
            Resign game?
          </h2>
          <p className="text-sm text-muted-foreground">
            Your opponent will win.
          </p>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              close();
              onResign();
            }}
          >
            Resign
          </Button>
          <Button
            variant="outline"
            size="lg"
            className="h-12 w-full"
            onClick={() => setView("menu")}
          >
            Cancel
          </Button>
        </MenuDialog>
      )}
      {view === "draw-offer" && (
        <MenuDialog labelledBy="menu-draw-offer" onDismiss={close}>
          <h2
            id="menu-draw-offer"
            className="text-2xl font-semibold tracking-tight"
          >
            Draw offered
          </h2>
          <p className="text-sm text-muted-foreground">
            Your opponent proposed a draw.
          </p>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              close();
              onAccept();
            }}
          >
            Accept
          </Button>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              close();
              onReject();
            }}
          >
            Decline
          </Button>
          <Button
            variant="outline"
            size="lg"
            className="h-12 w-full"
            onClick={() => setView("menu")}
          >
            Back
          </Button>
        </MenuDialog>
      )}
    </>
  );
}
