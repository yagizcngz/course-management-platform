import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.ayarlar";
import type { SettingsTab } from "@/lib/settingsTabs";
import { fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

const navigate = vi.fn();
vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => navigate,
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// the page reads ?tab= through its route; outside a router the test sets it here
let search: { tab?: SettingsTab } = {};
beforeEach(() => {
  navigate.mockClear();
  search = {};
  vi.spyOn(Route, "useSearch").mockImplementation((() => search) as typeof Route.useSearch);
});

const signIn = (role: string) =>
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: role }));

const profile = {
  id: 1,
  username: "demo_student",
  email: "demo@example.com",
  firstName: "Demo",
  lastName: "Student",
  isProfilePublic: true,
  receiveEmailNotifications: true,
};

/** Answers every call with `status`, except the paths in `ok`. */
const failExcept = (ok: Record<string, unknown>) =>
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const path = url.replace(/^https?:\/\/[^/]+/, "");
      return path in ok
        ? new Response(JSON.stringify(ok[path]), { status: 200 })
        : new Response("{}", { status: 500 });
    }),
  );

test("tabs point at the panel and arrow keys move to the next tab", async () => {
  signIn("User");
  stubApi({ "/api/profile/me": profile });
  renderPage(Route.options.component!);

  const account = await screen.findByRole("tab", { name: /Account/ });
  expect(account.getAttribute("aria-selected")).toBe("true");
  expect(screen.getByRole("tabpanel").getAttribute("aria-labelledby")).toBe(account.id);
  account.focus();
  await userEvent.keyboard("{ArrowRight}");
  expect(navigate).toHaveBeenCalledWith(expect.objectContaining({ search: { tab: "security" } }));
});

test("a failed profile load says so instead of showing blank account forms", async () => {
  signIn("User");
  failExcept({});
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByLabelText(i18n.t("settings.account.username"))).toBeNull();
});

test("a failed system settings load says so instead of an empty list", async () => {
  signIn("Admin");
  search = { tab: "system" };
  failExcept({ "/api/profile/me": profile });
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
});

test("a failed category load says so instead of an empty list", async () => {
  signIn("Admin");
  search = { tab: "categories" };
  failExcept({ "/api/profile/me": profile });
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
});

test("the privacy switch is named by its label", async () => {
  signIn("User");
  search = { tab: "privacy" };
  stubApi({ "/api/profile/me": profile });
  renderPage(Route.options.component!);

  const name = i18n.t("settings.privacy.publicProfile");
  expect((await screen.findByRole("switch", { name })).getAttribute("aria-checked")).toBe("true");
});
