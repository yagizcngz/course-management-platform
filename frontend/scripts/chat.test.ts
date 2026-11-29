import { test } from "node:test";
import assert from "node:assert/strict";
import { sameMessages } from "../src/lib/chat.ts";

const a = [
  { id: 1, readAt: "2026-11-26T10:00:00Z" },
  { id: 2, readAt: null },
];

test("a poll counts as new when a message arrives or a read mark changes", () => {
  assert.equal(
    sameMessages(
      a,
      a.map((m) => ({ ...m })),
    ),
    true,
  );
  assert.equal(sameMessages(null, a), false);
  assert.equal(sameMessages(a, [...a, { id: 3, readAt: null }]), false);
  // the partner reads our last message: same count and last id, but "seen" must appear
  assert.equal(sameMessages(a, [a[0], { id: 2, readAt: "2026-11-26T10:05:00Z" }]), false);
});
