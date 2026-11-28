import { vi } from "vitest";

/** Answers fetch by path (origin stripped); unknown paths get an empty list. Returns the mock. */
export const stubApi = (answers: Record<string, unknown>) => {
  const mock = vi.fn(async (url: string) => {
    const path = url.replace(/^https?:\/\/[^/]+/, "");
    return new Response(JSON.stringify(answers[path] ?? []), { status: 200 });
  });
  vi.stubGlobal("fetch", mock);
  return mock;
};

/** The paths a fetch mock was called with. */
export const calledPaths = (mock: ReturnType<typeof stubApi>) =>
  mock.mock.calls.map(([url]) => url.replace(/^https?:\/\/[^/]+/, ""));
