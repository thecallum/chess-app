import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { DrawControls } from "./draw-controls";

type Props = Parameters<typeof DrawControls>[0];

const props = (overrides: Partial<Props> = {}): Props => ({
  canOffer: false,
  canWithdraw: false,
  canRespond: false,
  wasDeclined: false,
  onOffer: vi.fn(),
  onWithdraw: vi.fn(),
  onAccept: vi.fn(),
  onReject: vi.fn(),
  ...overrides,
});

const propose = () => screen.queryByRole("button", { name: "Propose a draw" });
const withdraw = () => screen.queryByRole("button", { name: "Withdraw" });
const view = () => screen.queryByRole("button", { name: "View draw offer" });

describe("DrawControls", () => {
  it("renders nothing when no draw action is available", () => {
    // Act
    const { container } = render(<DrawControls {...props()} />);

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it.each([true, false])(
    "shows the propose button when canOffer is %s",
    (canOffer) => {
      // Arrange
      // canWithdraw keeps the controls visible when canOffer is false
      render(<DrawControls {...props({ canOffer, canWithdraw: !canOffer })} />);

      // Assert
      expect(!!propose()).toBe(canOffer);
    },
  );

  it.each([true, false])(
    "shows the withdraw button when canWithdraw is %s",
    (canWithdraw) => {
      // Arrange
      render(
        <DrawControls {...props({ canWithdraw, canOffer: !canWithdraw })} />,
      );

      // Assert
      expect(!!withdraw()).toBe(canWithdraw);
    },
  );

  it.each([true, false])(
    "shows the view offer button when canRespond is %s",
    (canRespond) => {
      // Arrange
      render(
        <DrawControls {...props({ canRespond, canOffer: !canRespond })} />,
      );

      // Assert
      expect(!!view()).toBe(canRespond);
    },
  );

  it("says there are no offers when nothing has been proposed", () => {
    // Act
    render(<DrawControls {...props({ canOffer: true })} />);

    // Assert
    expect(screen.getByRole("status")).toHaveTextContent("No draw offers");
  });

  it("says the draw was declined when the opponent declined", () => {
    // Act
    render(<DrawControls {...props({ canOffer: true, wasDeclined: true })} />);

    // Assert
    expect(screen.getByRole("status")).toHaveTextContent("Draw declined");
  });

  it("says the player proposed a draw when they can withdraw", () => {
    // Act
    render(<DrawControls {...props({ canWithdraw: true })} />);

    // Assert
    expect(screen.getByRole("status")).toHaveTextContent("You proposed a draw");
  });

  it("says the opponent proposed a draw when the player can respond", () => {
    // Act
    render(<DrawControls {...props({ canRespond: true })} />);

    // Assert
    expect(screen.getByRole("status")).toHaveTextContent(
      "Your opponent proposed a draw",
    );
  });

  it("calls onOffer when proposing a draw", async () => {
    // Arrange
    const onOffer = vi.fn();
    render(<DrawControls {...props({ canOffer: true, onOffer })} />);

    // Act
    await userEvent.click(propose()!);

    // Assert
    expect(onOffer).toHaveBeenCalledOnce();
  });

  it("calls onWithdraw when withdrawing", async () => {
    // Arrange
    const onWithdraw = vi.fn();
    render(<DrawControls {...props({ canWithdraw: true, onWithdraw })} />);

    // Act
    await userEvent.click(withdraw()!);

    // Assert
    expect(onWithdraw).toHaveBeenCalledOnce();
  });

  describe("the offer dialog", () => {
    it("is closed until the offer is viewed", () => {
      // Act
      render(<DrawControls {...props({ canRespond: true })} />);

      // Assert
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("opens when the offer is viewed", async () => {
      // Arrange
      render(<DrawControls {...props({ canRespond: true })} />);

      // Act
      await userEvent.click(view()!);

      // Assert
      expect(
        screen.getByRole("dialog", { name: "Draw offered" }),
      ).toBeInTheDocument();
    });

    it("accepts and closes without declining", async () => {
      // Arrange
      const onAccept = vi.fn();
      const onReject = vi.fn();
      render(
        <DrawControls {...props({ canRespond: true, onAccept, onReject })} />,
      );
      await userEvent.click(view()!);

      // Act
      await userEvent.click(
        within(screen.getByRole("dialog")).getByRole("button", {
          name: "Accept",
        }),
      );

      // Assert
      expect(onAccept).toHaveBeenCalledOnce();
      expect(onReject).not.toHaveBeenCalled();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("declines and closes without accepting", async () => {
      // Arrange
      const onAccept = vi.fn();
      const onReject = vi.fn();
      render(
        <DrawControls {...props({ canRespond: true, onAccept, onReject })} />,
      );
      await userEvent.click(view()!);

      // Act
      await userEvent.click(
        within(screen.getByRole("dialog")).getByRole("button", {
          name: "Decline",
        }),
      );

      // Assert
      expect(onReject).toHaveBeenCalledOnce();
      expect(onAccept).not.toHaveBeenCalled();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("closes without responding", async () => {
      // Arrange
      const onAccept = vi.fn();
      const onReject = vi.fn();
      render(
        <DrawControls {...props({ canRespond: true, onAccept, onReject })} />,
      );
      await userEvent.click(view()!);

      // Act
      await userEvent.click(screen.getByRole("button", { name: "Close" }));

      // Assert
      expect(onAccept).not.toHaveBeenCalled();
      expect(onReject).not.toHaveBeenCalled();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("closes when the offer is no longer open", async () => {
      // Arrange
      const { rerender } = render(
        <DrawControls {...props({ canRespond: true })} />,
      );
      await userEvent.click(view()!);

      // Act
      rerender(<DrawControls {...props({ canOffer: true })} />);

      // Assert
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });

    it("stays closed when a new offer arrives after it was closed", async () => {
      // Arrange
      const { rerender } = render(
        <DrawControls {...props({ canRespond: true })} />,
      );
      await userEvent.click(view()!);
      rerender(<DrawControls {...props({ canOffer: true })} />);

      // Act
      rerender(<DrawControls {...props({ canRespond: true })} />);

      // Assert
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    });
  });
});
