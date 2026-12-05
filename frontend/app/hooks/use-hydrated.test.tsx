import { act, renderHook } from "@testing-library/react";
import { hydrateRoot } from "react-dom/client";
import { renderToString } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { useHydrated } from "./use-hydrated";

function Probe() {
  return <p>{useHydrated() ? "hydrated" : "not hydrated"}</p>;
}

describe("useHydrated", () => {
  it("returns true when rendered on the client", () => {
    // Arrange & Act
    const { result } = renderHook(() => useHydrated());

    // Assert
    expect(result.current).toBe(true);
  });

  it("returns false when rendered on the server", () => {
    // Arrange & Act
    const html = renderToString(<Probe />);

    // Assert
    expect(html).toContain("not hydrated");
  });

  it("returns true once the server HTML has been hydrated", async () => {
    // Arrange
    const container = document.createElement("div");
    container.innerHTML = renderToString(<Probe />);

    // Act
    await act(async () => {
      hydrateRoot(container, <Probe />);
    });

    // Assert
    expect(container.textContent).toBe("hydrated");
  });
});
