import type { ReactNode } from "react";
import type { Course, TeacherSummary } from "@/lib/api";
import { dynamicLabel } from "@/lib/dynamicText";
import { cn } from "@/lib/utils";
import { CourseCard } from "./landing/CourseCard";

/**
 * Course cards in the catalogue's grid. Per-card extras: `meta` under the category, `overlay` on the
 * cover, `footer` controls under the card, `showPrice` and `selected`.
 */
export function CourseGrid({
  courses,
  teachers,
  onOpen,
  meta,
  overlay,
  footer,
  showPrice,
  selected,
  className,
}: {
  courses: Course[];
  teachers: TeacherSummary[];
  onOpen: (course: Course) => void;
  meta?: (course: Course) => ReactNode;
  overlay?: (course: Course) => ReactNode;
  footer?: (course: Course) => ReactNode;
  showPrice?: (course: Course) => boolean;
  selected?: (course: Course) => boolean;
  /** Replaces the column classes (the default fills a full-width page). */
  className?: string;
}) {
  return (
    <ul
      className={cn(
        "grid grid-cols-1 gap-x-8 gap-y-12",
        className ?? "sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4",
      )}
    >
      {courses.map((c) => (
        <li key={c.id}>
          <CourseCard
            course={c}
            teachers={teachers}
            label={dynamicLabel}
            description={dynamicLabel("descriptions", c.title, c.description)}
            onOpen={onOpen}
            meta={meta?.(c)}
            overlay={overlay?.(c)}
            footer={footer?.(c)}
            showPrice={showPrice?.(c)}
            selected={selected?.(c)}
          />
        </li>
      ))}
    </ul>
  );
}
