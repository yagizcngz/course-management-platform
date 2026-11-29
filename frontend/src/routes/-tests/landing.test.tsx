import { expect, test, vi } from "vitest";
import { waitFor } from "@testing-library/react";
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
