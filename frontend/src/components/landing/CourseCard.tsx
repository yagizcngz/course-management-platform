import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";
import type { TeacherSummary } from "@/lib/api";
import { getCourseImage, getTeacherBranches } from "@/lib/courses";
import { Portrait } from "./Portrait";
import { price } from "./catalog";
import type { LandingCourse, LandingProps } from "./shared";

/**
 * A course as a catalogue card: cover, category, price, title, summary and teacher. The title is the
 * card's button (its hit area covers the card), so the heading is not inside a button and `footer`
 * controls are not nested in one.
 */
export function CourseCard({
  course,
  teachers,
  label,
  description,
  onOpen,
  meta,
  overlay,
  footer,
  showPrice = true,
  selected = false,
}: {
  course: LandingCourse;
  teachers: TeacherSummary[];
  label: LandingProps["label"];
  description: string;
  onOpen: (course: LandingCourse) => void;
  /** Extra line under the category, such as the level. */
  meta?: ReactNode;
  /** Shown over the cover, such as the viewer's progress pill. */
  overlay?: ReactNode;
  /** Controls under the card (kept above the card's hit area). */
  footer?: ReactNode;
  showPrice?: boolean;
  /** Marks the card as picked in a multi-select. */
  selected?: boolean;
}) {
  return (
    <article
      className={`group relative flex h-full w-full flex-col ${selected ? "rounded-md ring-2 ring-gold ring-offset-4 ring-offset-background" : ""}`}
    >
      <div className="relative aspect-[4/3] w-full overflow-hidden bg-muted">
        <img
          src={getCourseImage(course)}
          alt=""
          loading="lazy"
          className="h-full w-full object-cover grayscale-[35%] transition-[filter] duration-700 ease-[cubic-bezier(0.16,1,0.3,1)] group-hover:grayscale-0"
        />
        {overlay}
      </div>
      <div className="mt-4 flex items-baseline justify-between gap-4 text-2xs font-medium uppercase tracking-[0.14em]">
        <span className="truncate text-gold">{label("categories", course.category)}</span>
        {showPrice && (
          <span className="shrink-0 text-sm normal-case tracking-normal tabular-nums">
            {price(course.price)}
          </span>
        )}
      </div>
      {meta}
      <h3 className="mt-2 line-clamp-2 font-serif text-2xl leading-tight">
        <button
          type="button"
          onClick={() => onOpen(course)}
          className="text-left decoration-gold decoration-1 underline-offset-4 group-hover:underline focus-visible:outline-none after:absolute after:inset-0 after:rounded-md focus-visible:after:ring-2 focus-visible:after:ring-gold"
        >
          {label("courses", course.title)}
        </button>
      </h3>
      {description && (
        <p className="mt-2 line-clamp-3 text-sm leading-relaxed text-muted-foreground">
          {description}
        </p>
      )}
      <CardInstructor course={course} teachers={teachers} />
      {footer && <div className="relative z-10 mt-4">{footer}</div>}
    </article>
  );
}

/** Finds a course's teacher by id, falling back to the instructor name for older courses. */
function teacherOf(course: LandingCourse, teachers: TeacherSummary[]) {
  return teachers.find(
    (t) => course.teacherId != null && String(t.id) === String(course.teacherId),
  );
}

function CardInstructor({
  course,
  teachers,
}: {
  course: LandingCourse;
  teachers: TeacherSummary[];
}) {
  const { t } = useTranslation();
  const teacher = teacherOf(course, teachers);
  const branches = teacher ? getTeacherBranches(teacher) : [];
  return (
    <div className="mt-auto flex items-center gap-3 pt-4">
      <Portrait
        teacher={teacher}
        name={course.teacherName ?? ""}
        className="h-9 w-9 shrink-0 rounded-full text-sm"
      />
      <span className="min-w-0 text-sm leading-tight">
        <span className="block truncate text-foreground">{course.teacherName || "—"}</span>
        <span className="block truncate text-xs text-muted-foreground">
          {branches.length
            ? t("guest.teacherOf", {
                branch: branches.map((b) => t(`dynamic.categories.${b}`, b)).join(", "),
              })
            : t("guest.instructor")}
        </span>
      </span>
    </div>
  );
}
