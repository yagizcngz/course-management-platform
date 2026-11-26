import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

const read = (path: string) => readFileSync(new URL(`../src/${path}`, import.meta.url), "utf8");

// a failed courses request used to become [] and read as "no courses" on the public pages
test("public pages tell a failed course load apart from an empty catalogue", () => {
  assert.match(
    read("components/landing/usePublicCatalog.ts"),
    /setCoursesFailed\(!Array\.isArray\(data\)\)/,
  );
  assert.match(read("routes/kurslar.tsx"), /coursesFailed \? t\("common\.loadFailed"\)/);
  assert.match(
    read("components/landing/shared.tsx"),
    /p\.coursesFailed\s*\?\s*t\("common\.loadFailed"\)/,
  );
});

// /egitmenler said "no instructors" while the API was down: the teachers request also failed into []
test("the instructors page tells a failed load apart from an empty list", () => {
  assert.match(
    read("components/landing/usePublicCatalog.ts"),
    /setTeachersFailed\(!Array\.isArray\(data\)\)/,
  );
  assert.match(read("routes/egitmenler.tsx"), /teachersFailed\s*\?\s*t\("common\.loadFailed"\)/);
});
