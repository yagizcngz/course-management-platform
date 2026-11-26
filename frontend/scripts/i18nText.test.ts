import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

// Static guards for user-visible text that must go through the locale files.
const read = (path: string) => readFileSync(new URL(`../src/${path}`, import.meta.url), "utf8");

test("forum like and delete failures have their own messages", () => {
  const page = read("routes/topluluk.tsx");
  const like = page.slice(page.indexOf("const like = async"), page.indexOf("const remove = async"));
  const remove = page.slice(page.indexOf("const remove = async"), page.indexOf("else load();"));
  assert.ok(like.includes("community.likeFailed") && !like.includes("community.postFailed"));
  assert.ok(remove.includes("community.deleteFailed") && !remove.includes("community.postFailed"));
});
