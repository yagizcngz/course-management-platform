import { expect, test, vi } from "vitest";
import { act, screen } from "@testing-library/react";
import i18n from "@/i18n";
import { AppSidebar } from "./AppSidebar";
import { fakeToken, teacherRole } from "@/test/fixtures";
import { renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  useLocation: () => ({ pathname: "/dashboard" }),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

const signIn = (role: string) =>
  localStorage.setItem("jwt_token", fakeToken({ sub: "5", [teacherRole]: role }));

test("the sidebar names the signed-in teacher and shows the balance", async () => {
  signIn("Teacher");
  stubApi({
    "/api/profile/me": { firstName: "Ada", lastName: "Lovelace", profilePictureUrl: null },
    "/api/wallet/me": { balance: 1250, ownedCourseIds: [] },
    "/api/messages/unread-count": { count: 0, friendRequests: 0 },
  });
  renderPage(AppSidebar);

  expect(await screen.findByText("Ada Lovelace")).not.toBeNull();
  expect(await screen.findByText(new RegExp(i18n.t("profile.roles.teacher")))).not.toBeNull();
  expect(await screen.findByText(/1.250,00/)).not.toBeNull();
});

// the role comes from the token (lib/community roleLabel); a SuperAdmin is an admin, not a student
test("the sidebar's role label says admin for a SuperAdmin and follows a language switch", async () => {
  signIn("SuperAdmin");
  stubApi({ "/api/messages/unread-count": { count: 0, friendRequests: 0 } });
  renderPage(AppSidebar);
  expect(await screen.findByText(i18n.t("profile.roles.admin"))).not.toBeNull();

  await act(() => i18n.changeLanguage("tr"));
  expect(screen.getByText(i18n.t("profile.roles.admin"))).not.toBeNull();
  await act(() => i18n.changeLanguage("en"));
});
