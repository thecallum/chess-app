import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { GameMenu } from "./game-menu";

type Props = Parameters<typeof GameMenu>[0];

const props = (overrides: Partial<Props> = {}): Props => ({
  canResign: false,
  canOffer: false,
  canWithdraw: false,
  canRespond: false,
  onResign: vi.fn(),
  onOffer: vi.fn(),
  onWithdraw: vi.fn(),
  onAccept: vi.fn(),
  onReject: vi.fn(),
  ...overrides,
});

const openMenu = () =>
  userEvent.click(screen.getByRole("button", { name: "Menu" }));
const button = (name: string) => screen.queryByRole("button", { name });

describe("GameMenu", () => {
  it("renders nothing when no action is available", () => {
    // Act
    const { container } = render(<GameMenu {...props()} />);

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it("shows the menu button without opening the menu", () => {
    // Act
    render(<GameMenu {...props({ canResign: true })} />);

    // Assert
    expect(button("Menu")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it.each([true, false])(
    "lists resign when canResign is %s",
    async (canResign) => {
      // Arrange
      // canOffer keeps the menu visible when canResign is false
      render(<GameMenu {...props({ canResign, canOffer: !canResign })} />);

      // Act
      await openMenu();

      // Assert
      expect(!!button("Resign")).toBe(canResign);
    },
  );

  it.each([true, false])(
    "lists propose a draw when canOffer is %s",
    async (canOffer) => {
      // Arrange
      render(<GameMenu {...props({ canOffer, canResign: !canOffer })} />);

      // Act
      await openMenu();

      // Assert
      expect(!!button("Propose a draw")).toBe(canOffer);
    },
  );

  it.each([true, false])(
    "lists withdraw when canWithdraw is %s",
    async (canWithdraw) => {
      // Arrange
      render(<GameMenu {...props({ canWithdraw, canResign: !canWithdraw })} />);

      // Act
      await openMenu();

      // Assert
      expect(!!button("Withdraw draw offer")).toBe(canWithdraw);
    },
  );

  it("proposes a draw and closes the menu", async () => {
    // Arrange
    const onOffer = vi.fn();
    render(<GameMenu {...props({ canOffer: true, onOffer })} />);
    await openMenu();

    // Act
    await userEvent.click(button("Propose a draw")!);

    // Assert
    expect(onOffer).toHaveBeenCalledOnce();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("withdraws the draw offer and closes the menu", async () => {
    // Arrange
    const onWithdraw = vi.fn();
    render(<GameMenu {...props({ canWithdraw: true, onWithdraw })} />);
    await openMenu();

    // Act
    await userEvent.click(button("Withdraw draw offer")!);

    // Assert
    expect(onWithdraw).toHaveBeenCalledOnce();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("closes the menu with the close button", async () => {
    // Arrange
    render(<GameMenu {...props({ canResign: true })} />);
    await openMenu();

    // Act
    await userEvent.click(button("Close")!);

    // Assert
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("asks to confirm without resigning when resign is chosen", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<GameMenu {...props({ canResign: true, onResign })} />);
    await openMenu();

    // Act
    await userEvent.click(button("Resign")!);

    // Assert
    expect(
      screen.getByRole("dialog", { name: "Resign game?" }),
    ).toBeInTheDocument();
    expect(onResign).not.toHaveBeenCalled();
  });

  it("resigns and closes the dialog when confirmed", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<GameMenu {...props({ canResign: true, onResign })} />);
    await openMenu();
    await userEvent.click(button("Resign")!);

    // Act
    await userEvent.click(
      within(screen.getByRole("dialog")).getByRole("button", {
        name: "Resign",
      }),
    );

    // Assert
    expect(onResign).toHaveBeenCalledOnce();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("goes back to the menu without resigning when cancelled", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<GameMenu {...props({ canResign: true, onResign })} />);
    await openMenu();
    await userEvent.click(button("Resign")!);

    // Act
    await userEvent.click(button("Cancel")!);

    // Assert
    expect(
      screen.getByRole("dialog", { name: "Game menu" }),
    ).toBeInTheDocument();
    expect(onResign).not.toHaveBeenCalled();
  });

  it.each([true, false])(
    "shows the view offer button when canRespond is %s",
    (canRespond) => {
      // Arrange
      render(<GameMenu {...props({ canRespond, canResign: !canRespond })} />);

      // Assert
      expect(!!button("View offer")).toBe(canRespond);
    },
  );

  it("opens the draw offer without responding when view offer is clicked", async () => {
    // Arrange
    const onAccept = vi.fn();
    const onReject = vi.fn();
    render(<GameMenu {...props({ canRespond: true, onAccept, onReject })} />);

    // Act
    await userEvent.click(button("View offer")!);

    // Assert
    expect(
      screen.getByRole("dialog", { name: "Draw offered" }),
    ).toBeInTheDocument();
    expect(onAccept).not.toHaveBeenCalled();
    expect(onReject).not.toHaveBeenCalled();
  });

  it("accepts the draw offer and closes the dialog", async () => {
    // Arrange
    const onAccept = vi.fn();
    render(<GameMenu {...props({ canRespond: true, onAccept })} />);
    await userEvent.click(button("View offer")!);

    // Act
    await userEvent.click(button("Accept")!);

    // Assert
    expect(onAccept).toHaveBeenCalledOnce();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("declines the draw offer and closes the dialog", async () => {
    // Arrange
    const onReject = vi.fn();
    render(<GameMenu {...props({ canRespond: true, onReject })} />);
    await userEvent.click(button("View offer")!);

    // Act
    await userEvent.click(button("Decline")!);

    // Assert
    expect(onReject).toHaveBeenCalledOnce();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("closes the draw offer dialog when the offer is withdrawn", async () => {
    // Arrange
    const { rerender } = render(
      <GameMenu {...props({ canRespond: true, canResign: true })} />,
    );
    await userEvent.click(button("View offer")!);

    // Act
    rerender(<GameMenu {...props({ canRespond: false, canResign: true })} />);

    // Assert
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it.each([true, false])(
    "shows the proposed draw text when canWithdraw is %s",
    (canWithdraw) => {
      // Arrange
      render(<GameMenu {...props({ canWithdraw, canResign: !canWithdraw })} />);

      // Assert
      expect(!!screen.queryByText("You proposed a draw")).toBe(canWithdraw);
    },
  );
});
