/** Tells the sidebar badge that a request was decided (it polls on its own otherwise). */
export const announce = () => window.dispatchEvent(new Event("requests-changed"));

/** Adds or removes one id. */
export const toggle = (ids: number[], id: number) =>
  ids.includes(id) ? ids.filter((x) => x !== id) : [...ids, id];
