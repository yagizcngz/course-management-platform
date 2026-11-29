import { afterEach, expect, test, vi } from "vitest";
import { act, render } from "@testing-library/react";
import { QueryClient } from "@tanstack/react-query";
import { createMemoryHistory, createRouter, RouterProvider } from "@tanstack/react-router";
import i18n from "@/i18n";
import { Route } from "../__root";

afterEach(() => i18n.changeLanguage("en"));

// page titles come from head(), which only re-runs when the router reloads
test("a language switch reloads the router so the page title follows it", async () => {
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("[]")),
  );
  const router = createRouter({
    routeTree: Route,
    history: createMemoryHistory(),
    context: { queryClient: new QueryClient() },
  });
  await router.load();
  render(<RouterProvider router={router} />);
  const invalidate = vi.spyOn(router, "invalidate");

  await act(() => i18n.changeLanguage("tr"));
  expect(invalidate).toHaveBeenCalled();
});
