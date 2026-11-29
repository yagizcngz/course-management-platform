import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.dashboard";
import { course, fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

beforeEach(() => localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "User" })));

test("course cards keep their titles out of buttons", async () => {
  stubApi({
    "/api/courses": [course({ title: "Zeta Atölyesi" })],
    "/api/courses/recommended": [course({ id: 2, title: "Eta Atölyesi" })],
  });
  const { container } = renderPage(Route.options.component!);
  await screen.findByText("Zeta Atölyesi");
  await screen.findByText("Eta Atölyesi");

  expect(container.querySelectorAll("button h3, button h4")).toHaveLength(0);
  expect(screen.getByRole("heading", { name: "Zeta Atölyesi" })).not.toBeNull();
});

test("failed course lists say so instead of 'no courses'", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) =>
      /\/api\/courses(\/recommended)?$/.test(url)
        ? new Response("{}", { status: 500 })
        : new Response("[]", { status: 200 }),
    ),
  );
  renderPage(Route.options.component!);

  expect(await screen.findAllByRole("alert")).toHaveLength(2);
  expect(screen.queryByText(i18n.t("dashboard.noCoursesFound"))).toBeNull();
  expect(screen.queryByText(i18n.t("dashboard.noRecommendedCourses"))).toBeNull();
});

test("an enrolled student can leave the course from its modal", async () => {
  stubApi({
    "/api/courses": [course({ title: "Zeta Atölyesi" })],
    "/api/enrollments/my-courses": [{ courseId: 1, progressPercent: 25 }],
    "/api/wallet/me": { ownedCourseIds: [1] },
  });
  renderPage(Route.options.component!);
  await userEvent.click(await screen.findByRole("button", { name: "Zeta Atölyesi" }));

  expect(
    await screen.findByRole("button", { name: i18n.t("courseModal.moreActions") }),
  ).not.toBeNull();
});
