import { beforeEach, expect, test, vi } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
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
