import { beforeEach, expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import i18n from "@/i18n";
import { Route } from "../_authenticated.istekler";
import { fakeToken, teacherRole } from "@/test/fixtures";
import { calledPaths, renderPage, stubApi } from "@/test/routes";

vi.mock("@tanstack/react-router", async (actual) => ({
  ...(await actual<typeof import("@tanstack/react-router")>()),
  useNavigate: () => vi.fn(),
}));

const support = (id: number, name: string, isResolved = false) => ({
  id,
  userId: null,
  name,
  email: `${id}@test`,
  phone: null,
  message: "sifre",
  createdAt: "2026-11-01T00:00:00Z",
  isResolved,
  replyMessage: isResolved ? "ok" : null,
  repliedAt: isResolved ? "2026-11-02T00:00:00Z" : null,
  userRole: "Guest",
});

const open = "/api/supportrequests?resolved=false&page=1&pageSize=20";
const answered = "/api/supportrequests?resolved=true&page=1&pageSize=20";

beforeEach(() =>
  localStorage.setItem("jwt_token", fakeToken({ sub: "1", [teacherRole]: "Admin" })),
);

test("support requests: one paged list per tab, searched on the server", async () => {
  const api = stubApi(
    {
      // the page opens on the first tab with something to decide
      "/api/dashboard/pending-requests": { teaching: 0, applications: 0, branches: 0, support: 21 },
      [open]: [support(1, "Ali")],
      [answered]: [support(2, "Can", true)],
      "/api/supportrequests?resolved=false&q=sifre&page=1&pageSize=20": [support(3, "Ece")],
    },
    { [open]: 21, [answered]: 1 },
  );
  renderPage(Route.options.component!);
  const user = userEvent.setup();

  expect(await screen.findByText("Ali")).not.toBeNull();
  expect(screen.getByText("Page 1 of 2")).not.toBeNull();

  await user.type(
    screen.getByRole("searchbox", { name: "Search name, e-mail or message" }),
    "sifre",
  );
  expect(await screen.findByText("Ece")).not.toBeNull();
  expect(calledPaths(api)).not.toContain("/api/supportrequests");
});

test("teacher applications page and search on the server", async () => {
  const app = {
    id: 1,
    userId: 5,
    username: "bora",
    fullName: "Bora Tan",
    email: "bt@test",
    branch: "Matematik",
    aboutMe: "x",
    status: "Pending",
    createdAt: "2026-11-01T00:00:00Z",
  };
  const api = stubApi(
    {
      "/api/dashboard/pending-requests": { teaching: 0, applications: 1, branches: 0, support: 0 },
      "/api/TeacherApplications?page=1&pageSize=20": [app],
      "/api/TeacherApplications?q=bora&page=1&pageSize=20": [app],
    },
    { "/api/TeacherApplications?page=1&pageSize=20": 21 },
  );
  renderPage(Route.options.component!);
  const user = userEvent.setup();

  expect(await screen.findByText("Bora Tan")).not.toBeNull();
  expect(screen.getByText("Page 1 of 2")).not.toBeNull();
  await user.type(
    screen.getByRole("searchbox", { name: "Search name, username or e-mail" }),
    "bora",
  );
  await waitFor(() =>
    expect(calledPaths(api)).toContain("/api/TeacherApplications?q=bora&page=1&pageSize=20"),
  );
});

/** Answers 500 for every path containing one of `failing`, the rest from `answers`. */
const stubFailing = (failing: string[], answers: Record<string, unknown> = {}) =>
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const path = url.replace(/^https?:\/\/[^/]+/, "");
      return failing.some((f) => path.includes(f))
        ? new Response("{}", { status: 500 })
        : new Response(JSON.stringify(answers[path] ?? []), { status: 200 });
    }),
  );

test("a failed teaching request load says so instead of 'no requests'", async () => {
  stubFailing(["/api/teachingrequests"], {
    "/api/dashboard/pending-requests": { teaching: 0, applications: 0, branches: 0, support: 0 },
  });
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByText(i18n.t("requests.noTeaching"))).toBeNull();
});

test("a failed branch request load says so instead of 'no requests'", async () => {
  stubFailing(["/api/teachers/branch-requests"], {
    "/api/dashboard/pending-requests": { teaching: 0, applications: 0, branches: 1, support: 0 },
  });
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("common.loadFailed"));
  expect(screen.queryByText(i18n.t("requests.noBranchChanges"))).toBeNull();
});

test("failed pending counts are reported", async () => {
  stubFailing(["/api/dashboard/pending-requests"]);
  renderPage(Route.options.component!);

  expect((await screen.findByRole("alert")).textContent).toBe(i18n.t("requests.countsFailed"));
});

test("edit mode checkboxes are named after the request's teacher", async () => {
  stubApi({
    "/api/dashboard/pending-requests": { teaching: 1, applications: 0, branches: 0, support: 0 },
    "/api/teachingrequests": [
      {
        id: 4,
        courseId: 1,
        courseTitle: "Kalkülüs",
        teacherId: 7,
        teacherName: "Ada Lovelace",
        status: "Pending",
        createdAt: "2026-11-01T00:00:00Z",
      },
    ],
  });
  renderPage(Route.options.component!);
  await screen.findByText("Ada Lovelace");
  await userEvent.click(screen.getByRole("button", { name: i18n.t("requests.editRequests") }));

  expect(
    screen.getByRole("checkbox", { name: i18n.t("common.selectRow", { name: "Ada Lovelace" }) }),
  ).not.toBeNull();
});
