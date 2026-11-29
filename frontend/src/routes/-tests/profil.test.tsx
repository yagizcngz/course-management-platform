import { expect, test, vi } from "vitest";
import { act, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.profil";
import { course, fakeToken, teacherRole } from "@/test/fixtures";
import { calledPaths, renderPage, stubApi } from "@/test/routes";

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

// the profile page had its own role names and showed a SuperAdmin as "SUPERADMIN"
test("a SuperAdmin is labelled as an admin", async () => {
  stubApi({ "/api/profile/me": { source: "superadmin", firstName: "Root", lastName: "User" } });
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "SuperAdmin" }));
  renderPage(Route.options.component!);

  expect(await screen.findByText(i18n.t("profile.roles.admin"))).not.toBeNull();
  expect(screen.queryByText(/superadmin/i)).toBeNull();
});

// an effect listing t re-ran on every language switch: it reloaded the profile and wiped unsaved edits
test("switching the language does not reload the profile", async () => {
  const api = stubApi({ "/api/profile/me": { source: "user", firstName: "Ada", lastName: "L" } });
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "User" }));
  renderPage(Route.options.component!);
  await screen.findAllByText(/Ada/);
  const before = calledPaths(api).filter((p) => p === "/api/profile/me").length;

  await act(() => i18n.changeLanguage("tr"));
  await act(() => i18n.changeLanguage("en"));
  expect(calledPaths(api).filter((p) => p === "/api/profile/me")).toHaveLength(before);
});

// the sidebar reads the same answer, so a saved name must reach it without a page reload
test("saving the profile reloads the shared profile answer", async () => {
  const api = stubApi({ "/api/profile/me": { source: "user", firstName: "Ada", lastName: "L" } });
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "User" }));
  renderPage(Route.options.component!);
  await screen.findAllByText(/Ada/);
  const loads = () => calledPaths(api).filter((p) => p === "/api/profile/me").length;
  const before = loads();

  await userEvent.click(screen.getByRole("button", { name: i18n.t("profile.saveProfile") }));
  await waitFor(() => expect(loads()).toBe(before + 2)); // the PUT and the reload
});
