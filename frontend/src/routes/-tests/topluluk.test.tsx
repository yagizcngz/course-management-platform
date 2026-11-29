import { expect, test, vi } from "vitest";
import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { toast } from "sonner";
import i18n from "@/i18n";
import { Route } from "../topluluk";
import { fakeToken } from "@/test/fixtures";
import { renderPage } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));
vi.mock("sonner", () => ({ toast: { error: vi.fn(), success: vi.fn() } }));

const me = { id: 70, username: "ada", firstName: "Ada", lastName: "Lovelace", role: "User" };

// both used to report "your post could not be sent"
test("a failed like and a failed delete each say what failed", async () => {
  vi.spyOn(Route, "useSearch").mockImplementation((() => ({
    konu: "software",
    baslik: 5,
  })) as typeof Route.useSearch);
  localStorage.setItem("jwt_token", fakeToken({ sub: "70" }));
  const thread = {
    id: 5,
    topic: "software",
    title: "Başlık",
    createdAt: "2026-11-26T10:00:00Z",
    posts: [
      {
        id: 9,
        body: "ilk yazı",
        createdAt: "2026-11-26T10:00:00Z",
        likes: 0,
        likedByMe: false,
        author: { ...me, profilePictureUrl: null },
      },
    ],
  };
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) =>
      init?.method
        ? new Response("", { status: 500 })
        : new Response(JSON.stringify(url.endsWith("/api/forum/threads/5") ? thread : [])),
    ),
  );

  renderPage(Route.options.component!);
  const user = userEvent.setup();
  await user.click(
    await screen.findByRole("button", { name: new RegExp(i18n.t("community.like")) }),
  );
  expect(toast.error).toHaveBeenLastCalledWith(i18n.t("community.likeFailed"));

  await user.click(screen.getByRole("button", { name: i18n.t("community.delete") }));
  await user.click(await screen.findByRole("button", { name: i18n.t("community.delete") }));
  expect(toast.error).toHaveBeenLastCalledWith(i18n.t("community.deleteFailed"));
});
