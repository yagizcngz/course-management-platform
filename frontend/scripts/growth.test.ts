import { test } from "node:test";
import assert from "node:assert/strict";
import { growthPercent } from "../src/lib/growth.ts";

test("growth from zero is 100% for any rise and 0 otherwise", () => {
  assert.equal(growthPercent(4, 0), 100);
  assert.equal(growthPercent(0, 0), 0);
  assert.equal(growthPercent(15, 10), 50);
});
