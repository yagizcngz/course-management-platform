import type { ComponentType } from "react";
import { vi } from "vitest";
import { render } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

/**
 * Answers fetch by path and query (origin stripped); unknown paths get an empty list. A path in `totals`
 * also answers X-Total-Count, as the paged lists do. Returns the mock.
 */
export const stubApi = (answers: Record<string, unknown>, totals: Record<string, number> = {}) => {
  // init is unused but typed, so tests can read the method and body of each call
  const mock = vi.fn(async (url: string, _init?: RequestInit) => {
    const path = url.replace(/^https?:\/\/[^/]+/, "");
    const headers: Record<string, string> =
      path in totals ? { "X-Total-Count": String(totals[path]) } : {};
    return new Response(JSON.stringify(answers[path] ?? []), { status: 200, headers });
  });
  vi.stubGlobal("fetch", mock);
  return mock;
};

/** The paths a fetch mock was called with. */
export const calledPaths = (mock: ReturnType<typeof stubApi>) =>
  mock.mock.calls.map(([url]) => url.replace(/^https?:\/\/[^/]+/, ""));

/** Renders a page component with its own query cache, as the app root provides one. */
export const renderPage = (Page: ComponentType) =>
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <Page />
    </QueryClientProvider>,
  );
