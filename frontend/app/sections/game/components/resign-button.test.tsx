import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { ResignButton } from "./resign-button";

describe("ResignButton", () => {
  it("shows the resign button without asking to confirm", () => {
    // Act
    render(<ResignButton onResign={vi.fn()} />);

    // Assert
    expect(screen.getByRole("button", { name: "Resign" })).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("asks to confirm without resigning when the button is clicked", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<ResignButton onResign={onResign} />);

    // Act
    await userEvent.click(screen.getByRole("button", { name: "Resign" }));

    // Assert
    expect(
      screen.getByRole("dialog", { name: "Resign game?" }),
    ).toBeInTheDocument();
    expect(onResign).not.toHaveBeenCalled();
  });

  it("resigns and closes the dialog when confirmed", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<ResignButton onResign={onResign} />);
    await userEvent.click(screen.getByRole("button", { name: "Resign" }));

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

  it("closes the dialog without resigning when cancelled", async () => {
    // Arrange
    const onResign = vi.fn();
    render(<ResignButton onResign={onResign} />);
    await userEvent.click(screen.getByRole("button", { name: "Resign" }));

    // Act
    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));

    // Assert
    expect(onResign).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });
});
