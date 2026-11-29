import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import i18n from "@/i18n";
import { Route as Courses } from "../kurslar";
import { Route as Instructors } from "../egitmenler";
import { renderPage } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// a failed request used to become [] and read as "no courses" / "no instructors"
beforeEach(() => {
  for (const route of [Courses, Instructors])
    vi.spyOn(route, "useSearch").mockImplementation((() => ({})) as typeof route.useSearch);
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("{}", { status: 500 })),
  );
});

test("the public catalogue tells a failed course load apart from an empty one", async () => {
  renderPage(Courses.options.component!);
  expect(await screen.findByText(i18n.t("common.loadFailed"))).not.toBeNull();
});

test("the instructors page tells a failed load apart from an empty list", async () => {
  renderPage(Instructors.options.component!);
  expect(await screen.findByText(i18n.t("common.loadFailed"))).not.toBeNull();
});
