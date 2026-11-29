import { beforeEach, expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.katalog";
import { course, fakeToken, teacher, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

// the page reads its filters through its route; outside a router they are empty
beforeEach(() => {
  vi.spyOn(Route, "useSearch").mockImplementation((() => ({})) as typeof Route.useSearch);
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "Admin" }));
});

test("course cards hold no controls inside other controls, in edit mode too", async () => {
  stubApi({
    "/api/courses": [course(), course({ id: 2, title: "Zeta Atölyesi" })],
    "/api/teachers": [teacher()],
  });
  const { container } = renderPage(Route.options.component!);
  await screen.findAllByText("Zeta Atölyesi");
  await userEvent.click(screen.getByRole("button", { name: i18n.t("courses.editCourses") }));

  expect(screen.getAllByRole("checkbox")).toHaveLength(2);
  const nested = container.querySelectorAll(
    "button button, button input, button h3, button h4, [role=button] input, [role=button] button, [role=button] h4",
  );
  expect(nested).toHaveLength(0);
});

test("a failed course load says so instead of 'no courses found'", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) =>
      /\/api\/courses$/.test(url)
        ? new Response("{}", { status: 500 })
        : new Response("[]", { status: 200 }),
    ),
  );
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByText(i18n.t("courses.notFound"))).toBeNull();
});

test("an enrolled student can leave the course from its modal", async () => {
  localStorage.setItem("jwt_token", fakeToken({ sub: "5", [teacherRole]: "User" }));
  stubApi({
    "/api/courses": [course({ title: "Zeta Atölyesi" })],
    "/api/enrollments/my-courses": [{ courseId: 1, progressPercent: 25 }],
    "/api/wallet/me": { ownedCourseIds: [1] },
  });
  renderPage(Route.options.component!);
  const [title] = await screen.findAllByRole("button", { name: "Zeta Atölyesi" });
  await userEvent.click(title);

  expect(
    await screen.findByRole("button", { name: i18n.t("courseModal.moreActions") }),
  ).not.toBeNull();
});
