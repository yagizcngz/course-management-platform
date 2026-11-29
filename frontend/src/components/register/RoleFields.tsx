import { GraduationCap, Presentation } from "lucide-react";
import { motion } from "motion/react";
import { useTranslation } from "react-i18next";
import { authInputClass, authLabelClass } from "@/components/AuthShell";
import { LoadFailed } from "@/components/LoadFailed";
import { dynamicLabel } from "@/lib/dynamicText";

/** Student or teacher applicant, as two pressed-state buttons. */
export function RolePicker({
  asTeacher,
  onChange,
}: {
  asTeacher: boolean;
  onChange: (asTeacher: boolean) => void;
}) {
  const { t } = useTranslation();
  return (
    <fieldset>
      <legend className={authLabelClass}>{t("register.roleLabel")}</legend>
      <div className="grid grid-cols-2 gap-1 rounded-2xl border border-border bg-secondary/60 p-1">
        {([false, true] as const).map((teacher) => {
          const Icon = teacher ? Presentation : GraduationCap;
          const active = asTeacher === teacher;
          return (
            <button
              key={String(teacher)}
              type="button"
              aria-pressed={active}
              onClick={() => onChange(teacher)}
              className="relative rounded-xl px-3 py-2.5 text-left transition-colors"
            >
              {active && (
                <motion.span
                  layoutId="role-pill"
                  className="absolute inset-0 rounded-xl border border-gold/50 bg-card shadow-sm"
                  transition={{ type: "spring", stiffness: 420, damping: 34 }}
                />
              )}
              <span className="relative flex items-center gap-2 text-sm font-medium">
                <Icon
                  aria-hidden="true"
                  className={`size-4 ${active ? "text-gold" : "text-muted-foreground"}`}
                />
                <span className={active ? "text-foreground" : "text-muted-foreground"}>
                  {t(teacher ? "register.roleTeacher" : "register.roleStudent")}
                </span>
              </span>
              <span className="relative mt-0.5 block text-2xs leading-snug text-muted-foreground">
                {t(teacher ? "register.roleTeacherDesc" : "register.roleStudentDesc")}
              </span>
            </button>
          );
        })}
      </div>
    </fieldset>
  );
}

/** A teacher applicant's branch and bio; a branch list that failed to load says so. */
export function TeacherFields({
  categories,
  categoriesFailed,
  branch,
  onBranch,
  bio,
  onBio,
  minBio,
}: {
  categories: string[];
  categoriesFailed: boolean;
  branch: string;
  onBranch: (v: string) => void;
  bio: string;
  onBio: (v: string) => void;
  minBio: number;
}) {
  const { t } = useTranslation();
  return (
    <div className="space-y-4 rounded-xl border border-gold/30 bg-gold/5 p-4 animate-in fade-in slide-in-from-top-2 duration-300">
      <p className="text-sm leading-relaxed text-muted-foreground">{t("register.applyIntro")}</p>
      <div>
        <label htmlFor="reg-branch" className={authLabelClass}>
          {t("register.branch")}
        </label>
        <select
          id="reg-branch"
          required
          className={authInputClass}
          value={branch}
          onChange={(e) => onBranch(e.target.value)}
        >
          <option value="">{t("register.branchPlaceholder")}</option>
          {categories.map((c) => (
            <option key={c} value={c}>
              {dynamicLabel("categories", c)}
            </option>
          ))}
        </select>
        {categoriesFailed && (
          <div className="mt-2">
            <LoadFailed />
          </div>
        )}
      </div>
      <div>
        <label htmlFor="reg-bio" className={authLabelClass}>
          {t("register.bio")}
        </label>
        <textarea
          id="reg-bio"
          required
          rows={4}
          minLength={minBio}
          maxLength={2000}
          aria-describedby="reg-bio-hint"
          placeholder={t("register.bioPlaceholder")}
          className={`${authInputClass} resize-y`}
          value={bio}
          onChange={(e) => onBio(e.target.value)}
        />
        <p id="reg-bio-hint" className="mt-1 text-xs text-muted-foreground">
          {t("register.bioHint", { count: minBio, length: bio.trim().length })}
        </p>
      </div>
    </div>
  );
}
