import { afterEach, expect, test, vi } from "vitest";
import { act, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.mesajlar";
import { calledPaths, renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
  Link: ({ children }: { children: React.ReactNode }) => children,
}));

afterEach(() => vi.useRealTimers());

const partner = {
  id: 7,
  username: "ada",
  firstName: "Ada",
  lastName: "Lovelace",
  role: "User",
  profilePictureUrl: null,
};
const message = (id: number, readAt: string | null = null) => ({
  id,
  body: `mesaj ${id}`,
  createdAt: "2026-11-26T10:00:00Z",
  readAt,
  fromMe: true,
});

// every poll used to fire messages-read, so the sidebar refetched its counts every ten seconds
test("the chat only announces messages-read when a poll brings something new", async () => {
  vi.useFakeTimers({ toFake: ["setInterval", "clearInterval"] });
  vi.spyOn(Route, "useSearch").mockImplementation((() => ({ u: 7 })) as typeof Route.useSearch);
  const answers: Record<string, unknown> = {
    "/api/messages/conversations": [
      {
        user: partner,
        isFriend: true,
        lastMessage: null,
        lastAt: null,
        lastFromMe: true,
        unread: 0,
      },
    ],
    "/api/friends": { friends: [], incoming: [], outgoing: [] },
    "/api/messages/7": [message(1)],
  };
  const fetchMock = stubApi(answers);
  const reads = vi.fn();
  window.addEventListener("messages-read", reads);
  const polls = () => calledPaths(fetchMock).filter((p) => p === "/api/messages/7").length;
  const poll = async (count: number) => {
    await act(() => vi.advanceTimersByTimeAsync(10_000));
    await waitFor(() => expect(polls()).toBe(count));
  };

  renderPage(Route.options.component!);
  expect(await screen.findByText("mesaj 1")).not.toBeNull();
  expect(reads).toHaveBeenCalledTimes(1);

  await poll(2); // nothing changed
  expect(reads).toHaveBeenCalledTimes(1);

  answers["/api/messages/7"] = [message(1, "2026-11-26T10:05:00Z")]; // the partner read it
  await poll(3);
  await waitFor(() => expect(reads).toHaveBeenCalledTimes(2));
  window.removeEventListener("messages-read", reads);
});

// a failed search used to look like "nobody found"
test("a failed friend search says so", async () => {
  vi.spyOn(Route, "useSearch").mockImplementation((() => ({})) as typeof Route.useSearch);
  stubApi({ "/api/friends": { friends: [], incoming: [], outgoing: [] } });
  const ok = vi.mocked(fetch);
  vi.stubGlobal(
    "fetch",
    vi.fn((url: string, init?: RequestInit) =>
      url.includes("/api/friends/search")
        ? Promise.resolve(new Response("", { status: 500 }))
        : ok(url, init),
    ),
  );
  renderPage(Route.options.component!);
  const user = userEvent.setup();

  await user.click(await screen.findByRole("tab", { name: i18n.t("community.friends") }));
  await user.type(await screen.findByRole("searchbox"), "gra");
  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
});
