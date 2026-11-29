import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import { Route } from "../_authenticated.profil";
import { course, fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

test("a teacher's profile lists the courses from /api/teachers/me/courses", async () => {
  const answers: Record<string, unknown> = {
    "/api/profile/me": { role: "Teacher", firstName: "Ada", lastName: "Lovelace" },
    "/api/teachers/me/courses": [course({ title: "Sayısal Yöntemler Atölyesi" })],
  };
  const fetchMock = vi.fn(async (url: string) => {
    const path = url.replace(/^https?:\/\/[^/]+/, "");
    return new Response(JSON.stringify(answers[path] ?? []), { status: 200 });
  });
  vi.stubGlobal("fetch", fetchMock);
  localStorage.setItem("jwt_token", fakeToken({ sub: "70", [teacherRole]: "Teacher" }));

  renderPage(Route.options.component!);

  expect(await screen.findByText("Sayısal Yöntemler Atölyesi")).not.toBeNull();
  // the whole catalogue is not downloaded to find them
  expect(fetchMock.mock.calls.some(([url]) => /\/api\/courses$/.test(url))).toBe(false);
});
