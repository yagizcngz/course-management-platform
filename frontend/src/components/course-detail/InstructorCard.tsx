import { User } from "lucide-react";
import { useTranslation } from "react-i18next";
import type { Course, PublicTeacher, Teacher } from "@/lib/api";
import { getTeacherBranches, resolveImageSrc } from "@/lib/courses";
import { dynamicLabel } from "@/lib/dynamicText";
import { initialsOf } from "@/lib/utils";
import { SectionHeading } from "./SectionHeading";

/** The course's teacher: photo, branches, bio and (public list only) their other courses. */
export function InstructorCard({
  course,
  teachers,
}: {
  course: Course;
  teachers: (Teacher | PublicTeacher)[];
}) {
  const { t } = useTranslation();
  const name = course.teacherName || t("courseModal.unknownInstructor");
  const match = course.teacherId != null ? teachers.find((m) => m.id === course.teacherId) : null;
  const branches = match ? getTeacherBranches(match) : [];
  // the teacher's other courses; only the public endpoint returns them
  const others = match && "courses" in match ? match.courses.filter((c) => c.id !== course.id) : [];

  return (
    <section>
      <SectionHeading icon={User}>{t("courseModal.instructorProfile")}</SectionHeading>
      <div className="flex items-start gap-4 bg-background border border-border rounded-xl p-4">
        {match?.profilePictureUrl ? (
          <img
            src={resolveImageSrc(match.profilePictureUrl)}
            alt={name}
            className="size-14 rounded-full object-cover border border-border shrink-0"
          />
        ) : (
          <div className="size-14 rounded-full bg-primary text-primary-foreground flex items-center justify-center text-lg font-mono uppercase shrink-0">
            {initialsOf(name) || "E"}
          </div>
        )}
        <div className="min-w-0 flex-1 overflow-hidden">
          <p className="font-medium break-words [overflow-wrap:anywhere]">{name}</p>
          <p className="text-2xs text-muted-foreground uppercase tracking-widest mb-2">
            {branches.length
              ? branches.map((b) => dynamicLabel("categories", b)).join(" · ")
              : t("courseModal.instructorRole")}
          </p>
          <p className="text-sm text-muted-foreground leading-6 whitespace-pre-line break-words [overflow-wrap:anywhere]">
            {match?.aboutMe || t("courseModal.noInstructorBio")}
          </p>
          {others.length > 0 && (
            <div className="mt-3 border-t border-border pt-3">
              <p className="text-2xs font-medium uppercase tracking-widest text-muted-foreground mb-1.5">
                {t("courseModal.otherCourses")}
              </p>
              <ul className="flex flex-wrap gap-1.5">
                {others.map((c) => (
                  <li
                    key={c.id}
                    className="rounded-full border border-border px-2.5 py-0.5 text-xs text-foreground"
                  >
                    {dynamicLabel("courses", c.title)}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>
      </div>
    </section>
  );
}
