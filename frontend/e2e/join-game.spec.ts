import { expect, test } from "@playwright/test";

test("a friend can join a game with its invite code", async ({
  page,
  browser,
}) => {
  // The host creates a game.
  await page.goto("/play/setup/play-with-friends");
  await page.getByRole("button", { name: "Create game" }).click();
  await expect(page).toHaveURL(/\/play\/games\/.+/);
  // The code shows once the game has loaded, so wait for it.
  await expect(page.getByLabel("Invite code")).not.toBeEmpty();
  const code = await page.getByLabel("Invite code").inputValue();

  // The guest is a separate browser context, so it gets its own session.
  const guestContext = await browser.newContext();
  const guest = await guestContext.newPage();
  await guest.goto("/play/setup/play-with-friends");
  await guest.getByLabel("Invite code").fill(code);
  await guest.getByRole("button", { name: "Join game" }).click();

  await expect(guest).toHaveURL(/\/play\/games\/.+/);
  await expect(guest.getByText(/you are playing (white|black)/i)).toBeVisible();

  await guestContext.close();
});

test("a friend can join a game by opening the invite link", async ({
  browser,
}) => {
  // The host creates a game and copies the invite link.
  const hostContext = await browser.newContext({
    permissions: ["clipboard-read", "clipboard-write"],
  });
  const host = await hostContext.newPage();
  await host.goto("/play/setup/play-with-friends");
  await host.getByRole("button", { name: "Create game" }).click();
  await expect(host).toHaveURL(/\/play\/games\/.+/);
  await host.getByRole("button", { name: "Copy invite link" }).click();
  const link = await host.evaluate(() => navigator.clipboard.readText());

  // The guest is a separate browser context, so it gets its own session.
  const guestContext = await browser.newContext();
  const guest = await guestContext.newPage();
  await guest.goto(link);

  await expect(guest).toHaveURL(/\/play\/games\/.+/);
  await expect(guest.getByText(/you are playing (white|black)/i)).toBeVisible();

  await hostContext.close();
  await guestContext.close();
});
