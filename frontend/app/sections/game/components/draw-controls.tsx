import { useState } from "react";
import { Button } from "~/components/ui/button";
import { MenuDialog } from "./menu-dialog";

// The draw controls beside Resign. Which ones show depends on the latest offer:
// none or closed (propose), sent by this player (withdraw), or sent by the opponent
// (a button that opens a dialog to accept or decline).
export function DrawControls({
  canOffer,
  canWithdraw,
  canRespond,
  wasDeclined,
  onOffer,
  onWithdraw,
  onAccept,
  onReject,
}: {
  canOffer: boolean;
  canWithdraw: boolean;
  canRespond: boolean;
  wasDeclined: boolean; // The opponent declined this player's last offer.
  onOffer: () => void;
  onWithdraw: () => void;
  onAccept: () => void;
  onReject: () => void;
}) {
  const [viewing, setViewing] = useState(false);

  // The offer was closed (withdrawn, or a move rejected it), so the dialog goes too.
  if (!canRespond && viewing) setViewing(false);

  const gameIsOver = !canOffer && !canWithdraw && !canRespond;
  if (gameIsOver) return null;

  let text = "No draw offers";
  if (wasDeclined) text = "Draw declined";
  if (canWithdraw) text = "You proposed a draw";
  if (canRespond) text = "Your opponent proposed a draw";

  return (
    <div
      role="group"
      aria-label="Draw offer"
      className="flex flex-wrap items-center gap-3"
    >
      {canOffer && (
        <Button size="lg" className="h-12 px-4" onClick={onOffer}>
          Propose a draw
        </Button>
      )}
      {canWithdraw && (
        <Button size="lg" className="h-12 px-4" onClick={onWithdraw}>
          Withdraw
        </Button>
      )}
      {canRespond && (
        <Button
          size="lg"
          className="h-12 px-4"
          onClick={() => setViewing(true)}
        >
          View draw offer
        </Button>
      )}
      <p role="status" className="text-sm text-muted-foreground">
        {text}
      </p>
      {canRespond && viewing && (
        <MenuDialog labelledBy="draw-offer" onDismiss={() => setViewing(false)}>
          <h2 id="draw-offer" className="text-2xl font-semibold tracking-tight">
            Draw offered
          </h2>
          <p className="text-sm text-muted-foreground">
            Your opponent proposed a draw.
          </p>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              setViewing(false);
              onAccept();
            }}
          >
            Accept
          </Button>
          <Button
            size="lg"
            className="h-12 w-full"
            onClick={() => {
              setViewing(false);
              onReject();
            }}
          >
            Decline
          </Button>
          <Button
            variant="outline"
            size="lg"
            className="h-12 w-full"
            onClick={() => setViewing(false)}
          >
            Close
          </Button>
        </MenuDialog>
      )}
    </div>
  );
}
