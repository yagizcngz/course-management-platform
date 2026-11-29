import type { ReactNode } from "react";
import type { Course, TeacherSummary } from "@/lib/api";
import { dynamicLabel } from "@/lib/dynamicText";
import { CourseCard } from "./landing/CourseCard";

/** Course cards in the catalogue's grid; `meta` adds a line under a card's category. */
export function CourseGrid({
  courses,
  teachers,
  onOpen,
  meta,
}: {
  courses: Course[];
  teachers: TeacherSummary[];
  onOpen: (course: Course) => void;
  meta?: (course: Course) => ReactNode;
}) {
  return (
    <ul className="grid grid-cols-1 gap-x-8 gap-y-12 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">
      {courses.map((c) => (
        <li key={c.id}>
          <CourseCard
            course={c}
            teachers={teachers}
            label={dynamicLabel}
            description={dynamicLabel("descriptions", c.title, c.description)}
            onOpen={onOpen}
            meta={meta?.(c)}
          />
        </li>
      ))}
    </ul>
  );
}
