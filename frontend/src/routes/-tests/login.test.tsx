import { expect, test, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import i18n from "@/i18n";
import { Route } from "../login";
import { getToken } from "@/lib/auth";
import { fakeToken } from "@/test/fixtures";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));
// WebGL is not available in jsdom
vi.mock("@/components/effects/three/LedgerScene", () => ({ LedgerScene: () => null }));

// the cache outlives a sign-out, so the next account briefly saw the previous one's name and balance
test("signing in drops the answers cached for the previous account", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response(JSON.stringify({ token: fakeToken({ sub: "2" }) }))),
  );
  const client = new QueryClient();
  client.setQueryData(["/api/profile/me"], { firstName: "Önceki" });
  const Page = Route.options.component!;
  render(
    <QueryClientProvider client={client}>
      <Page />
    </QueryClientProvider>,
  );

  const user = userEvent.setup();
  await user.type(screen.getByLabelText(i18n.t("login.usernameOrEmail")), "demo_student");
  await user.type(screen.getByLabelText(i18n.t("login.password")), "secret");
  await user.keyboard("{Enter}");

  await waitFor(() => expect(getToken()).not.toBeNull());
  expect(client.getQueryData(["/api/profile/me"])).toBeUndefined();
});
