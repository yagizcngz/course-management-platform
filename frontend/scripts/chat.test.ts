import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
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

// every poll used to fire messages-read, so the sidebar refetched its counts every ten seconds
test("the chat only announces messages-read when the poll brought something new", () => {
  const page = readFileSync(
    new URL("../src/routes/_authenticated.mesajlar.tsx", import.meta.url),
    "utf8",
  );
  const load = page.slice(
    page.indexOf("const load = useCallback"),
    page.indexOf("useEffect(", page.indexOf("const load = useCallback")),
  );
  assert.match(load, /sameMessages\(/);
  assert.match(load, /if \(changed\) \{[^}]*dispatchEvent\(new Event\("messages-read"\)\)/);
});
