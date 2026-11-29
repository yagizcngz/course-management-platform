import { test } from "node:test";
import assert from "node:assert/strict";
import { tabForKey, tabOrDefault, tabsFor } from "../src/lib/settingsTabs.ts";

test("each role sees only its own sections", () => {
  assert.deepEqual(tabsFor(false), ["account", "security", "preferences", "privacy", "purchases"]);
  assert.deepEqual(tabsFor(true), [
    "account",
    "security",
    "preferences",
    "privacy",
    "system",
    "categories",
  ]);
});

test("a tab the role lacks falls back to account", () => {
  assert.equal(tabOrDefault("system", false), "account");
  assert.equal(tabOrDefault("purchases", true), "account");
  assert.equal(tabOrDefault(undefined, false), "account");
  assert.equal(tabOrDefault("purchases", false), "purchases");
  assert.equal(tabOrDefault("categories", true), "categories");
});

test("arrow keys move between tabs and wrap; Home/End jump to the ends", () => {
  const tabs = tabsFor(false);
  assert.equal(tabForKey(tabs, "account", "ArrowRight"), "security");
  assert.equal(tabForKey(tabs, "purchases", "ArrowRight"), "account");
  assert.equal(tabForKey(tabs, "account", "ArrowLeft"), "purchases");
  assert.equal(tabForKey(tabs, "privacy", "Home"), "account");
  assert.equal(tabForKey(tabs, "account", "End"), "purchases");
  assert.equal(tabForKey(tabs, "account", "Enter"), undefined);
});
