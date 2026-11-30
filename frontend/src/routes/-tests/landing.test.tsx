import { expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import i18n from "@/i18n";
import { Route } from "../index";
import { fakeToken } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

const navigate = vi.hoisted(() => vi.fn());
vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => navigate,
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// the landing page used to send any stored token to /dashboard, and the guard then bounced an expired one to /login
test("the landing page sends a live token to the dashboard and keeps an expired one here", async () => {
  const fetchMock = stubApi({});
  localStorage.setItem("jwt_token", fakeToken({ exp: Date.now() / 1000 - 60 }));
  const expired = renderPage(Route.options.component!);
  await waitFor(() => expect(fetchMock).toHaveBeenCalled());
  expect(navigate).not.toHaveBeenCalled();
  expired.unmount();

  localStorage.setItem("jwt_token", fakeToken({}));
  renderPage(Route.options.component!);
  await waitFor(() => expect(navigate).toHaveBeenCalledWith({ to: "/dashboard", replace: true }));
});

// a failed course request used to become [] and read as "no courses yet"
test("the landing page tells a failed course load apart from an empty catalogue", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("", { status: 500 })),
  );
  renderPage(Route.options.component!);
  expect((await screen.findAllByText(i18n.t("common.loadFailed"))).length).toBeGreaterThan(0);
  expect(screen.queryByText(i18n.t("guest.noCourses"))).toBeNull();
});

// a failed teachers request used to make the landing's teachers section vanish without a word
test("the landing page says the teachers failed to load", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) =>
      url.includes("/api/teachers/public")
        ? new Response("", { status: 500 })
        : new Response("[]", { status: 200 }),
    ),
  );
  renderPage(Route.options.component!);
  expect(await screen.findByText(i18n.t("guest.teachersTitle"))).not.toBeNull();
  expect(screen.getByRole("alert").textContent).toBe(i18n.t("common.loadFailed"));
});
