import { defineConfig } from "vitest/config";
import viteReact from "@vitejs/plugin-react";

// Component tests (src/**/*.test.tsx) in jsdom; the Node tests in scripts/ keep their own runner.
export default defineConfig({
  plugins: [viteReact()],
  resolve: { tsconfigPaths: true },
  test: {
    environment: "jsdom",
    include: ["src/**/*.test.{ts,tsx}"],
    setupFiles: ["src/test/setup.ts"],
  },
});
