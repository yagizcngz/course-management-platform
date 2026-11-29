import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.cuzdan";
import { fakeToken } from "@/test/fixtures";
import { renderPage } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

const wallet = (balance: number) => ({
  balance,
  ownedCourseIds: [],
  refundableCourseIds: [],
  purchases: [],
  refundWindowDays: 7,
  spent: 0,
  earned: 0,
  transactions: [],
  topUpEnabled: true,
});

test("the wallet page says when the wallet failed to load", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("", { status: 500 })),
  );
  renderPage(Route.options.component!);
  expect(await screen.findByText(i18n.t("wallet.loadFailed"))).not.toBeNull();
});

test("a top-up reloads the balance from the API", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  let balance = 100;
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    if (init?.method === "POST") {
      balance += 250;
      return new Response(JSON.stringify({ balance }));
    }
    return new Response(JSON.stringify(url.endsWith("/api/wallet/me") ? wallet(balance) : []));
  });
  vi.stubGlobal("fetch", fetchMock);
  renderPage(Route.options.component!);

  await userEvent.click(await screen.findByRole("button", { name: /250,00/ }));
  expect(await screen.findByText(/350,00/)).not.toBeNull();
  expect(fetchMock.mock.calls.filter(([, init]) => init?.method === "POST")).toHaveLength(1);
});
