import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Edit2, X } from "lucide-react";
import { Modal, ModalTitle } from "@/components/Modal";
import { ProfileRecord } from "@/components/ProfileModal";
import { resolveImageSrc } from "@/lib/courses";
import { dynamicLabel } from "@/lib/dynamicText";
import { initialsOf } from "@/lib/utils";
import { PersonEditForm } from "./PersonEditForm";
import {
  fullNameOf,
  isActive,
  isTeacher,
  nsOf,
  type Branches,
  type Person,
  type PersonKind,
} from "./types";

/** Read-only profile with an edit switch; the same modal serves students and teachers. */
export function PersonProfileModal({
  kind,
  person,
  branches,
  onClose,
  onSaved,
}: {
  kind: PersonKind;
  person: Person;
  branches?: Branches;
  onClose: () => void;
  onSaved: (updated: Person) => void;
}) {
  const { t } = useTranslation();
  const ns = nsOf(kind);
  const [editing, setEditing] = useState(false);
  const name = fullNameOf(person);
  const active = isActive(person);

  return (
    <Modal onClose={onClose} className="rounded-2xl p-8 flex flex-col items-center">
      <button
        type="button"
        onClick={onClose}
        aria-label={t("common.close")}
        className="absolute top-4 right-4 text-muted-foreground hover:text-foreground transition-colors"
      >
        <X className="size-5" />
      </button>

      {editing ? (
        <PersonEditForm
          kind={kind}
          person={person}
          branches={branches}
          onCancel={() => setEditing(false)}
          onSaved={(updated) => {
            onSaved(updated);
            setEditing(false);
          }}
        />
      ) : (
        <>
          <button
            type="button"
            onClick={() => setEditing(true)}
            className="absolute top-4 right-14 flex items-center gap-1.5 text-xs font-medium border border-border rounded-md px-3 py-1.5 hover:bg-foreground/5 transition-colors"
          >
            <Edit2 className="size-3.5" />
            {t(`${ns}.edit`)}
          </button>

          <div className="relative mb-4 mt-2">
            {person.profilePictureUrl ? (
              <img
                src={resolveImageSrc(person.profilePictureUrl)}
                alt={t("profile.photoAlt")}
                className="size-24 rounded-full object-cover shadow-md border border-border"
              />
            ) : (
              <div className="size-24 rounded-full bg-primary text-primary-foreground flex items-center justify-center text-3xl font-mono uppercase shadow-md">
                {initialsOf(name)}
              </div>
            )}
          </div>

          <ModalTitle className="text-xl font-bold text-foreground mb-1 text-center">
            {name || t(kind === "student" ? "students.unnamedStudent" : "teachers.unnamedTeacher")}
          </ModalTitle>
          <p
            className={`text-2xs tracking-[0.2em] font-medium uppercase text-muted-foreground ${
              isTeacher(person) ? "mb-2" : "mb-8"
            }`}
          >
            {t(kind === "student" ? "students.studentRole" : "teachers.teacherRole")}
          </p>
          {isTeacher(person) && (
            <span
              className={`mb-8 inline-block px-2 py-1 text-2xs font-medium rounded-sm ${
                active ? "bg-success/10 text-success" : "bg-muted text-muted-foreground"
              }`}
            >
              {t(active ? "teachers.active" : "teachers.inactive")}
            </span>
          )}

          <div className="w-full space-y-6 text-left">
            <div>
              <h3 className="text-sm font-bold text-foreground/80 mb-2">{t(`${ns}.aboutMe`)}</h3>
              <p className="text-sm text-foreground wrap-break-words whitespace-pre-wrap break-all">
                {person.aboutMe || t(`${ns}.noBio`)}
              </p>
              {!isTeacher(person) && (
                <p className="text-xs text-muted-foreground mt-1 font-mono">
                  {t("students.studentNo")} {person.studentNumber || "-"}
                </p>
              )}
            </div>

            {isTeacher(person) && (
              <div>
                <h3 className="text-sm font-bold text-foreground/80 mb-2">
                  {t("teachers.branch")}
                </h3>
                <p className="text-sm text-foreground">
                  {person.branch ? dynamicLabel("categories", person.branch) : "-"}
                </p>
              </div>
            )}

            {/* badges and courses, the same record a public profile shows */}
            {person.id != null && <ProfileRecord target={{ kind, id: Number(person.id) }} />}
          </div>
        </>
      )}
    </Modal>
  );
}
