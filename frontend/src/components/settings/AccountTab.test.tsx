import { expect, test, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import i18n from "@/i18n";
import type { Profile } from "@/lib/api";
import { fakeToken } from "@/test/fixtures";
import { stubApi } from "@/test/routes";
import { AccountTab } from "./AccountTab";

vi.mock("@tanstack/react-router", () => ({
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// the cached profile kept the old address after a confirmed change, so other pages showed it
test("a confirmed e-mail change refreshes the cached profile", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  stubApi({});
  const profile = { username: "ada", email: "old@test" } as Profile;
  const client = new QueryClient();
  client.setQueryData(["/api/profile/me"], profile);
  render(
    <QueryClientProvider client={client}>
      <AccountTab profile={profile} />
    </QueryClientProvider>,
  );
  const user = userEvent.setup();

  const email = screen.getByLabelText(i18n.t("settings.account.email"));
  await user.clear(email);
  await user.type(email, "new@test");
  await user.type(screen.getByLabelText(i18n.t("settings.account.currentPassword")), "secret");
  await user.click(screen.getByRole("button", { name: i18n.t("register.sendCode") }));
  await user.type(await screen.findByLabelText(i18n.t("register.verificationCode")), "123456");
  await user.click(screen.getByRole("button", { name: i18n.t("settings.account.updateEmail") }));

  await waitFor(() => expect(client.getQueryState(["/api/profile/me"])?.isInvalidated).toBe(true));
});
