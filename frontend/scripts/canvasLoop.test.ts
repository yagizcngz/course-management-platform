import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

// The decorative canvases used to keep requestAnimationFrame (and a getComputedStyle every 30 frames)
// running while scrolled out of view; the loop must stop off-screen and restart when visible again.
test("the canvas loop stops off-screen and restarts when it comes back into view", () => {
  const src = readFileSync(
    new URL("../src/components/effects/useCanvasLoop.ts", import.meta.url),
    "utf8",
  );
  const tick = src.slice(
    src.indexOf("const tick ="),
    src.indexOf("resize();", src.indexOf("const tick =")),
  );
  assert.ok(
    tick.indexOf("if (!visible") < tick.indexOf("requestAnimationFrame(tick)"),
    "checks visibility before rescheduling",
  );
  assert.match(tick, /if \(!visible[^)]*\) \{\s*raf = 0;\s*return;/);
  assert.match(src, /if \(visible && !raf\) raf = requestAnimationFrame\(tick\)/);
});
