import { expect, test } from "@playwright/test";

test("the banner shows while a player has a game in progress and goes once it ends", async ({
  page,
  browser,
}) => {
  const banner = page.getByRole("link", { name: /your game is in progress/i });

  // Player one creates a game.
  await page.goto("/play/setup/play-with-friends");
  await page.getByRole("button", { name: "Create game" }).click();
  await expect(page).toHaveURL(/\/play\/games\/.+/);
  await expect(page.getByLabel("Invite code")).not.toBeEmpty();
  const code = await page.getByLabel("Invite code").inputValue();

  // Player two is a separate browser context, so they get their own session, and joins.
  const guestContext = await browser.newContext();
  const guest = await guestContext.newPage();
  await guest.goto("/play/setup/play-with-friends");
  await guest.getByLabel("Invite code").fill(code);
  await guest.getByRole("button", { name: "Join game" }).click();
  await expect(guest).toHaveURL(/\/play\/games\/.+/);
  await expect(guest.getByText(/you are playing (white|black)/i)).toBeVisible();

  // Back on the home page, player one sees the banner.
  await page.goto("/");
  await expect(banner).toBeVisible();

  // Resume takes them to their games, and from there into the game.
  await banner.click();
  await expect(page).toHaveURL(/\/play\/games$/);
  await page.getByRole("link", { name: /you are playing/i }).click();
  await expect(page).toHaveURL(/\/play\/games\/.+/);

  // They resign, and confirm.
  await page.getByRole("button", { name: "Resign" }).click();
  await page
    .getByRole("dialog", { name: "Resign game?" })
    .getByRole("button", { name: "Resign" })
    .click();
  await expect(page.getByRole("dialog", { name: "Game over" })).toBeVisible();

  // Back on the home page, the banner is gone. Waits for the games to load first, so the
  // banner can't be missing just because nothing has arrived yet.
  await Promise.all([
    page.waitForResponse(
      (response) =>
        response.url().endsWith("/api/games") &&
        response.request().method() === "GET",
    ),
    page.goto("/"),
  ]);
  await page.waitForLoadState("networkidle");
  await expect(banner).toHaveCount(0);

  await guestContext.close();
});
