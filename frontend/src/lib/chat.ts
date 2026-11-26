type Row = { id: number; readAt: string | null };

/** True when a chat poll brought nothing new: the same messages with the same read marks. */
export const sameMessages = (prev: readonly Row[] | null, next: readonly Row[]) =>
  !!prev &&
  prev.length === next.length &&
  prev.every((m, i) => m.id === next[i].id && m.readAt === next[i].readAt);
