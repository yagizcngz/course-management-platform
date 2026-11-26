import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";

// An effect or callback that lists `t` or `i18n` from useTranslation re-runs on every language switch
// (react-i18next hands out new ones): it reloads the data and, on the profile page, wiped unsaved edits.
// They call i18next.t instead. Hooks that only translate (useMemo, label builders) may list them.
const src = new URL("../src/", import.meta.url).pathname.replace(/^\/(\w:)/, "$1");
const files = (readdirSync(src, { recursive: true }) as string[])
  .filter((f) => /\.tsx?$/.test(f) && !f.startsWith(join("components", "ui")))
  .map((f) => join(src, f));

test("effects and callbacks that load data do not depend on t or i18n", () => {
  const bad: string[] = [];
  for (const f of files) {
    const text = readFileSync(f, "utf8");
    // the deps array closing a hook call, inline (`}, [t]);`) or on its own line (`),\n [t],\n );`)
    for (const m of text.matchAll(/[})],?\s*\[([^\]]*)\],?\s*\)/g)) {
      const deps = m[1].split(",").map((d) => d.trim());
      if (!deps.some((d) => d === "t" || d === "i18n")) continue;
      const hook = [
        ...text.slice(0, m.index).matchAll(/\buse(Effect|Callback|Memo|LayoutEffect)\(/g),
      ].at(-1);
      const body = text.slice(hook?.index, m.index);
      if (hook?.[1] !== "Memo" && /\bfetch\(|\bapi\b|\bgetJson\b/.test(body))
        bad.push(`${f}: ${m[0]}`);
    }
  }
  assert.deepEqual(bad, []);
});
