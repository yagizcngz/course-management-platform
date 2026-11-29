import { useState } from "react";
import { Users } from "lucide-react";
import { useTranslation } from "react-i18next";
import type { Enrollment } from "@/lib/api";
import { formatDate } from "@/lib/utils";
import { SectionHeading } from "./SectionHeading";

/** The course's students (its teacher and admins only); a name opens its number and enrollment date. */
export function ParticipantList({ participants }: { participants: Enrollment[] }) {
  const { t, i18n } = useTranslation();
  const [open, setOpen] = useState<number | null>(null);

  return (
    <section id="participants-section">
      <SectionHeading icon={Users}>{t("courseModal.enrolledStudents")}</SectionHeading>
      <ul className="text-sm text-foreground space-y-2 max-h-48 overflow-y-auto pr-2">
        {participants.map((enr) => (
          <li key={enr.id} className="flex flex-col gap-1">
            <button
              type="button"
              aria-expanded={open === enr.id}
              onClick={() => setOpen(open === enr.id ? null : enr.id)}
              className="flex items-center gap-2 text-left hover:text-primary transition-colors w-full"
            >
              <span className="size-1.5 rounded-full bg-foreground/50 shrink-0" />
              <span className="font-medium">{enr.studentFullName}</span>
            </button>
            {open === enr.id && (
              <dl className="ml-3.5 mt-0.5 animate-reveal text-2xs text-muted-foreground border-l-2 border-primary/20 pl-2.5 py-0.5 space-y-1">
                <div>
                  <dt className="inline font-medium text-foreground/70">
                    {t("courseModal.studentNumber")}:
                  </dt>{" "}
                  <dd className="inline">{enr.studentNumber || "-"}</dd>
                </div>
                <div>
                  <dt className="inline font-medium text-foreground/70">
                    {t("courseModal.enrollmentDate")}:
                  </dt>{" "}
                  <dd className="inline">{formatDate(enr.enrollmentDate, i18n.language)}</dd>
                </div>
              </dl>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}
