import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { loadCourseStats, onCourseStats, refreshCourseStats } from "../src/lib/courseStats.ts";
import type { CourseStats } from "../src/lib/showcase.ts";

const stats = (avg: number) => [{ courseId: 1, averageRating: avg }] as unknown as CourseStats[];

// refreshCourseStats used to only drop the cache, so cards already on screen kept the old stars
test("a refresh reloads the stats and hands them to subscribers", async (t) => {
  let answer = stats(3);
  let calls = 0;
  t.mock.method(globalThis, "fetch", async () => {
    calls++;
    return new Response(JSON.stringify(answer));
  });
  assert.deepEqual(await loadCourseStats(), stats(3));
  const seen: CourseStats[][] = [];
  const off = onCourseStats((s) => seen.push(s));
  answer = stats(5);
  await refreshCourseStats();
  assert.equal(calls, 2);
  assert.deepEqual(seen, [stats(5)]);
  assert.deepEqual(await loadCourseStats(), stats(5)); // cached again, no third request
  assert.equal(calls, 2);

  // a failed reload keeps what is on screen; an unsubscribed listener hears nothing
  t.mock.method(globalThis, "fetch", async () => new Response("", { status: 500 }));
  await refreshCourseStats();
  assert.deepEqual(seen, [stats(5)]);
  t.mock.method(globalThis, "fetch", async () => new Response(JSON.stringify(stats(4))));
  off();
  await refreshCourseStats();
  assert.deepEqual(seen, [stats(5)]);
});

test("useCourseStats subscribes to refreshes", () => {
  const hook = readFileSync(
    new URL("../src/components/useCourseStats.ts", import.meta.url),
    "utf8",
  );
  assert.match(hook, /onCourseStats\(setList\)/);
});
