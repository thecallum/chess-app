import { describe, expect, it } from "vitest";
import { buildInviteLink } from "./build-invite-link";

describe("buildInviteLink", () => {
  it("puts the code in the join path under the origin", () => {
    // Arrange
    const origin = "https://chess.example.com";
    const code = "AE4905C80F4B";

    // Act
    const link = buildInviteLink(origin, code);

    // Assert
    expect(link).toBe("https://chess.example.com/play/join/AE4905C80F4B");
  });

  it("keeps the port when the origin has one", () => {
    // Arrange
    const origin = "http://localhost:5173";

    // Act
    const link = buildInviteLink(origin, "ABC123");

    // Assert
    expect(link).toBe("http://localhost:5173/play/join/ABC123");
  });

  it("encodes characters that are not safe in a path", () => {
    // Arrange
    const code = "A/B?C#D";

    // Act
    const link = buildInviteLink("https://chess.example.com", code);

    // Assert
    expect(link).toBe("https://chess.example.com/play/join/A%2FB%3FC%23D");
  });
});
