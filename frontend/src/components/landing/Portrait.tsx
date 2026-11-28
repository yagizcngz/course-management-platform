import { type TeacherSummary } from "@/lib/api";
import { resolveImageSrc } from "@/lib/courses";

/** A teacher's photo, or their initials when there is none. */
export function Portrait({
  teacher,
  name,
  className,
}: {
  teacher?: TeacherSummary;
  name: string;
  className: string;
}) {
  const src = teacher?.profilePictureUrl;
  const initials = name
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0])
    .join("");
  return src ? (
    <img
      src={resolveImageSrc(src)}
      alt=""
      loading="lazy"
      className={`bg-muted object-cover ${className}`}
    />
  ) : (
    <span
      aria-hidden="true"
      className={`flex items-center justify-center bg-secondary font-serif text-foreground ${className}`}
    >
      {initials}
    </span>
  );
}
