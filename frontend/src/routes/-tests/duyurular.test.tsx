import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import i18n from "@/i18n";
import { Route } from "../_authenticated.duyurular";
import { fakeToken } from "@/test/fixtures";
import { renderPage } from "@/test/routes";

// a failed load used to read as "no announcements"
test("a failed announcements load says so instead of looking empty", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("", { status: 500 })),
  );
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByText(i18n.t("dashboard.noAnnouncements"))).toBeNull();
});
