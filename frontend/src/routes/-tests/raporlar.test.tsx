import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import { Route } from "../_authenticated.raporlar";
import { fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
}));

const sales = {
  sales: 42,
  refunds: 1,
  grossRevenue: 1000,
  teacherEarnings: 700,
  platformRevenue: 300,
  totalBalances: 50,
  monthly: [],
  topCourses: [],
};

// a failed report says so on the page, and the sales figures that did load stay on screen
test("a failed report request is shown, not hidden behind zeros", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "Admin" }));
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) =>
      url.includes("/api/dashboard/report")
        ? new Response(JSON.stringify({ message: "x" }), { status: 500 })
        : new Response(JSON.stringify(sales), { status: 200 }),
    ),
  );
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toMatch(/x|load/i);
  expect(await screen.findByText("42")).not.toBeNull();
});
