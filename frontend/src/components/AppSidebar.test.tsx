import { expect, test, vi } from "vitest";
import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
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

// sign-out kept the cache, so the previous account's profile and wallet stayed in memory until the next sign-in
test("signing out drops the cached answers", async () => {
  signIn("Teacher");
  stubApi({
    "/api/profile/me": { firstName: "Ada", lastName: "Lovelace", profilePictureUrl: null },
    "/api/messages/unread-count": { count: 0, friendRequests: 0 },
  });
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const clear = vi.spyOn(client, "clear");
  render(
    <QueryClientProvider client={client}>
      <AppSidebar />
    </QueryClientProvider>,
  );

  await userEvent.click(await screen.findByText("Ada Lovelace"));
  await userEvent.click(await screen.findByRole("button", { name: i18n.t("sidebar.logout") }));
  expect(clear).toHaveBeenCalled();
});
