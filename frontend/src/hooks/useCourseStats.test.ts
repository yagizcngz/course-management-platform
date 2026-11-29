import { expect, test, vi } from "vitest";
import { act, renderHook, waitFor } from "@testing-library/react";
import { refreshCourseStats, useCourseStats } from "./useCourseStats";

// refreshCourseStats used to only drop the cache, so cards already on screen kept the old numbers
test("a mounted useCourseStats shows the stats a refresh brings", async () => {
  let students = 3;
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response(JSON.stringify([{ courseId: 1, students }]))),
  );
  const { result } = renderHook(() => useCourseStats());
  await waitFor(() => expect(result.current.byId.get(1)?.students).toBe(3));

  students = 5;
  await act(() => refreshCourseStats());
  expect(result.current.byId.get(1)?.students).toBe(5);
  vi.unstubAllGlobals();
});
