import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

// the catalogue's course modal offered "join" but not "leave", unlike the dashboard and "my courses"
const routes = new URL("../src/routes/", import.meta.url).pathname.replace(/^\/(\w:)/, "$1");

test("every course modal that can join a course can also leave it", () => {
  const bad = readdirSync(routes)
    .filter((f) => f.endsWith(".tsx"))
    .filter((f) => {
      const text = readFileSync(join(routes, f), "utf8");
      return [...text.matchAll(/<CourseDetailModal[\s\S]*?\/>/g)].some(
        ([tag]) => tag.includes("onJoin=") && !tag.includes("onLeave="),
      );
    });
  assert.deepEqual(bad, []);
});
