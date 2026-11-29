import { expect, test, vi } from "vitest";
import { act, render } from "@testing-library/react";
import { useCanvasLoop } from "./useCanvasLoop";

function Canvas({ draw }: { draw: () => void }) {
  return <canvas ref={useCanvasLoop(draw)} />;
}

// The decorative canvases used to keep requestAnimationFrame (and a getComputedStyle every 30 frames)
// running while scrolled out of view; the loop must stop off-screen and restart when visible again.
test("the canvas loop stops off-screen and restarts when it comes back into view", () => {
  vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({
    clearRect() {},
  } as unknown as CanvasRenderingContext2D);
  let frames: FrameRequestCallback[] = [];
  vi.stubGlobal("requestAnimationFrame", (cb: FrameRequestCallback) => frames.push(cb));
  vi.stubGlobal("cancelAnimationFrame", () => {});
  let setVisible = (_: boolean) => {};
  vi.stubGlobal(
    "IntersectionObserver",
    class {
      constructor(cb: (entries: { isIntersecting: boolean }[]) => void) {
        setVisible = (isIntersecting) => cb([{ isIntersecting }]);
      }
      observe() {}
      disconnect() {}
    },
  );
  // runs the frames queued so far; each frame may queue the next
  const step = (n: number) => {
    for (let i = 0; i < n; i++) {
      const queued = frames;
      frames = [];
      queued.forEach((cb) => cb(performance.now()));
    }
  };

  const draw = vi.fn();
  render(<Canvas draw={draw} />);
  step(5);
  expect(draw).toHaveBeenCalledTimes(5);

  act(() => setVisible(false));
  step(5);
  expect(draw).toHaveBeenCalledTimes(5); // stopped, nothing left queued
  expect(frames).toHaveLength(0);

  act(() => setVisible(true));
  step(3);
  expect(draw).toHaveBeenCalledTimes(8);
  vi.unstubAllGlobals();
});
