import { expect, test } from "@playwright/test";

test("two players who join the queue are matched into a game", async ({
  browser,
}) => {
  // Each player is a separate browser context, so each gets their own session.
  const firstContext = await browser.newContext();
  const first = await firstContext.newPage();
  const secondContext = await browser.newContext();
  const second = await secondContext.newPage();

  // Both open the play online page and join the queue.
  for (const page of [first, second]) {
    await page.goto("/play/setup/play-online");
    await page.getByRole("button", { name: "Join queue" }).click();
    await expect(page.getByText(/looking for an opponent/i)).toBeVisible();
  }

  // The scheduler matches waiting players every few seconds, so allow for that.
  await expect(first).toHaveURL(/\/play\/games\/.+/, { timeout: 20_000 });
  await expect(second).toHaveURL(/\/play\/games\/.+/, { timeout: 20_000 });

  // Both are in the same game, as opposite colours.
  expect(second.url()).toBe(first.url());
  const colourOf = async (page: typeof first) =>
    (await page.getByText(/you are playing (white|black)/i).textContent())
      ?.toLowerCase()
      .match(/white|black/)?.[0];
  const firstColour = await colourOf(first);
  const secondColour = await colourOf(second);
  expect([firstColour, secondColour].sort()).toEqual(["black", "white"]);

  await firstContext.close();
  await secondContext.close();
});
