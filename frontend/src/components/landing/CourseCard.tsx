import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";
import {
  getCourseImage,
  getTeacherBranches,
  getTeacherFullName,
  type CourseData,
  type TeacherLiteDto,
} from "../courseHelpers";
import { Portrait } from "./Portrait";
import { price } from "./catalog";
import type { LandingCourse, LandingProps } from "./shared";

/** A course as a catalogue card: cover, category, price, title, summary and teacher. */
export function CourseCard({
  course,
  index,
  teachers,
  label,
  description,
  onOpen,
  meta,
}: {
  course: LandingCourse;
  index: number;
  teachers: TeacherLiteDto[];
  label: LandingProps["label"];
  description: string;
  onOpen: (course: LandingCourse) => void;
  /** Extra line under the category, such as the level. */
  meta?: ReactNode;
}) {
  return (
    <button
      type="button"
      onClick={() => onOpen(course)}
      className="group flex h-full w-full flex-col text-left"
    >
      <div className="relative aspect-[4/3] w-full overflow-hidden bg-muted">
        <img
          src={getCourseImage(course as unknown as CourseData, index)}
          alt=""
          loading="lazy"
          className="h-full w-full object-cover grayscale-[35%] transition-[transform,filter] duration-700 ease-[cubic-bezier(0.16,1,0.3,1)] group-hover:scale-[1.04] group-hover:grayscale-0"
        />
      </div>
      <div className="mt-4 flex items-baseline justify-between gap-4 text-[11px] font-medium uppercase tracking-[0.14em]">
        <span className="truncate text-gold">{label("categories", course.category)}</span>
        <span className="shrink-0 text-sm normal-case tracking-normal tabular-nums">
          {price(course.price)}
        </span>
      </div>
      {meta}
      <h3 className="mt-2 line-clamp-2 font-serif text-2xl leading-tight decoration-gold decoration-1 underline-offset-4 group-hover:underline">
        {label("courses", course.title)}
      </h3>
      {description && (
        <p className="mt-2 line-clamp-3 text-sm leading-relaxed text-muted-foreground">
          {description}
        </p>
      )}
      <CardInstructor course={course} teachers={teachers} />
    </button>
  );
}

/** Finds a course's teacher by id, falling back to the instructor name for older courses. */
function teacherOf(course: LandingCourse, teachers: TeacherLiteDto[]) {
  const byId = teachers.find(
    (t) => course.teacherId != null && String(t.id) === String(course.teacherId),
  );
  const name = course.instructor.trim().toLowerCase();
  return byId ?? teachers.find((t) => getTeacherFullName(t).toLowerCase() === name);
}

function CardInstructor({
  course,
  teachers,
}: {
  course: LandingCourse;
  teachers: TeacherLiteDto[];
}) {
  const { t } = useTranslation();
  const teacher = teacherOf(course, teachers);
  const branches = teacher ? getTeacherBranches(teacher) : [];
  return (
    <div className="mt-auto flex items-center gap-3 pt-4">
      <Portrait
        teacher={teacher}
        name={course.instructor}
        className="h-9 w-9 shrink-0 rounded-full text-sm"
      />
      <span className="min-w-0 text-sm leading-tight">
        <span className="block truncate text-foreground">{course.instructor || "—"}</span>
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
