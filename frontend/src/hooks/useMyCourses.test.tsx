import { beforeEach, expect, test, vi } from "vitest";
import { act, renderHook, waitFor } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { toast } from "sonner";
import { notifyCoursesChanged, useMyCourses } from "./useMyCourses";
import { fakeToken } from "@/test/fixtures";
import { clearSession } from "@/lib/auth";

vi.mock("sonner", () => ({ toast: { error: vi.fn(), success: vi.fn() } }));

const wallet = { balance: 0, ownedCourseIds: [3], refundableCourseIds: [], purchases: [] };
let answers: Record<string, number>;

beforeEach(() => {
  vi.mocked(toast.error).mockClear();
  localStorage.setItem("jwt_token", fakeToken({ sub: "5" }));
  answers = { "/api/enrollments/my-courses": 200, "/api/wallet/me": 200 };
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string) => {
      const path = url.replace(/^https?:\/\/[^/]+/, "");
      const status = answers[path] ?? 200;
      const body = path === "/api/wallet/me" ? wallet : [];
      return new Response(status === 200 ? JSON.stringify(body) : "", { status });
    }),
  );
});

const mount = () =>
  renderHook(() => useMyCourses(), {
    wrapper: ({ children }) => (
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        {children}
      </QueryClientProvider>
    ),
  });

// "none" used to be the answer before the lists arrived or after they failed, so an owned course offered a purchase
test("an owned course is not reported as buyable while the lists load or after they fail", async () => {
  answers["/api/wallet/me"] = 500;
  const { result } = mount();
  expect(result.current.relation(3)).toBe("unknown");
  await waitFor(() => expect(toast.error).toHaveBeenCalled());
  expect(result.current.relation(3)).toBe("unknown");
});

test("a guest's relation stays none", () => {
  clearSession();
  const { result } = mount();
  expect(result.current.relation(3)).toBe("none");
});

// a failed wallet fetch used to be ignored, so owned courses showed as buyable without a word
test("a failed wallet fetch is reported", async () => {
  answers["/api/wallet/me"] = 500;
  mount();
  await waitFor(() => expect(toast.error).toHaveBeenCalled());
});

// a failed reload used to keep the last owned list silently, so a refunded course still showed as owned
test("a failed wallet reload after a course change is reported", async () => {
  const { result } = mount();
  await waitFor(() => expect(result.current.relation(3)).toBe("owned"));
  expect(toast.error).not.toHaveBeenCalled();

  answers["/api/wallet/me"] = 500;
  act(() => notifyCoursesChanged());
  await waitFor(() => expect(toast.error).toHaveBeenCalled());
});
