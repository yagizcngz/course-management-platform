import { useEffect, useState } from "react";
import { AlertCircle, BookOpen, CheckCircle2, Edit2, Users, X } from "lucide-react";
import { useNavigate } from "@tanstack/react-router";
import { useTranslation } from "react-i18next";
import { useLenis } from "lenis/react";
import { Modal, ModalTitle } from "./Modal";
import { CourseRatingCard } from "./CourseRatingCard";
import { CourseActions } from "./course-detail/CourseActions";
import { CourseEditForm } from "./course-detail/CourseEditForm";
import { CourseSyllabus } from "./course-detail/CourseSyllabus";
import { InstructorCard } from "./course-detail/InstructorCard";
import { ParticipantList } from "./course-detail/ParticipantList";
import { SectionHeading } from "./course-detail/SectionHeading";
import { useCourseStats } from "@/hooks/useCourseStats";
import { useCourseEnrollments } from "@/hooks/queries";
import { dynamicLabel } from "@/lib/dynamicText";
import type { Course, PublicTeacher, Teacher } from "@/lib/api";
import {
  getRoleFromToken,
  getToken,
  isAdminRole as isAdmin,
  isTeacherRole as isTeacher,
  parseJwt,
} from "@/lib/auth";
import {
  getCourseImage,
  getTeacherBranches,
  teacherGone,
  type CourseRelation,
} from "@/lib/courses";

interface CourseDetailModalProps {
  course: Course;
  onClose: () => void;
  /** The admin list (/api/teachers) inside the app, the public one on guest pages. */
  teachers: (Teacher | PublicTeacher)[];
  categories: string[];
  onSaved: (updated: Course) => void;
  /** The viewer's standing on the course (`courseRelation`); decides buy, join, rejoin or watch. */
  relation?: CourseRelation;
  onJoin?: () => void;
  onLeave?: () => void;
}

const chip =
  "flex items-center gap-1.5 px-3 py-1.5 rounded-full border border-border bg-background text-xs font-medium";

export function CourseDetailModal({
  course,
  onClose,
  teachers,
  categories,
  onSaved,
  relation = "none",
  onJoin,
  onLeave,
}: CourseDetailModalProps) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [isEditing, setIsEditing] = useState(false);
  const [status, setStatus] = useState<{ type: "success" | "error"; text: string } | null>(null);
  const notify = (type: "success" | "error", text: string) => setStatus({ type, text });

  const courseId = course.id;
  useEffect(() => {
    setIsEditing(false);
    setStatus(null);
  }, [courseId]);

  // each new message restarts the 3 s timer, so an older timer cannot hide a newer message
  useEffect(() => {
    if (!status) return;
    const id = window.setTimeout(() => setStatus(null), 3000);
    return () => window.clearTimeout(id);
  }, [status]);

  // freeze the page behind the dialog: Lenis (landing page) would otherwise keep
  // consuming wheel/touch events and move the background instead of the dialog
  const lenis = useLenis();
  useEffect(() => {
    lenis?.stop();
    const html = document.documentElement;
    const prev = html.style.overflow;
    html.style.overflow = "hidden";
    return () => {
      html.style.overflow = prev;
      lenis?.start();
    };
  }, [lenis]);

  const title = dynamicLabel("courses", course.title || t("courseModal.unnamedCourse"));
  const category = dynamicLabel("categories", course.category || t("courseModal.general"));
  // "Category · Subcategory · Level" over the cover
  const kicker = [
    category,
    course.subCategory && dynamicLabel("subCategories", course.subCategory),
    course.level && t(`catalog.levels.${course.level}`, course.level),
  ]
    .filter(Boolean)
    .join(" · ");
  const price = Number(course.price) || 0;
  const openCoursePage = () => navigate({ to: "/kurs/$id", params: { id: String(courseId) } });

  // the viewer, from the token: decides the teacher and admin controls
  const payload = parseJwt(getToken() ?? "") ?? {};
  const role = getRoleFromToken();
  const userId: string =
    payload["http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"] ||
    payload.sub ||
    "";
  const isAdminRole = isAdmin(role);
  const isTeacherRole = isTeacher(role);
  // the signed-in teacher's row, by the account id in the token (only the admin list carries userId)
  const myTeacher = teachers.find(
    (m) => "userId" in m && m.userId != null && String(m.userId) === userId,
  );
  const teachesThis =
    isTeacherRole && course.teacherId != null && course.teacherId === myTeacher?.id;
  const canManage = isAdminRole || teachesThis;

  // the count is public (/api/courses/stats); names only for the course's teacher and admins
  const enrolled = useCourseStats().byId.get(courseId)?.students ?? 0;
  const participants = useCourseEnrollments(courseId, canManage).data ?? [];
  const capacityText = course.maxCapacity
    ? t("courseModal.capacityFull", { enrolled, capacity: course.maxCapacity })
    : t("courseModal.capacityRegistered", { enrolled });

  return (
    <Modal onClose={onClose} className="rounded-2xl max-w-2xl overscroll-contain">
      <button
        type="button"
        autoFocus
        aria-label={t("common.close")}
        onClick={onClose}
        className="absolute top-4 right-4 z-10 bg-background/80 backdrop-blur-sm rounded-full p-1.5 text-foreground hover:bg-background transition-colors"
      >
        <X className="size-5" />
      </button>

      <div className="w-full aspect-video relative overflow-hidden bg-muted">
        <img src={getCourseImage(course)} alt={title} className="w-full h-full object-cover" />
        <div
          className="absolute inset-0"
          style={{
            backgroundImage: "linear-gradient(180deg, rgba(0,0,0,0) 40%, rgba(0,0,0,0.75) 100%)",
          }}
        />
        <div className="absolute bottom-4 left-6 right-6 text-white">
          <span className="text-2xs font-mono uppercase tracking-widest opacity-90">{kicker}</span>
          <ModalTitle className="text-2xl font-bold leading-tight">{title}</ModalTitle>
        </div>
      </div>

      <div className="p-6 space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex flex-wrap gap-3">
            <span className={chip}>₺{price}</span>
            {canManage ? (
              <button
                type="button"
                disabled={participants.length === 0}
                onClick={() =>
                  document
                    .getElementById("participants-section")
                    ?.scrollIntoView({ behavior: "smooth" })
                }
                className={`${chip} hover:bg-foreground/5 disabled:cursor-default transition-colors`}
              >
                <Users className="size-3.5" />
                {capacityText}
              </button>
            ) : (
              <span className={chip}>
                <Users className="size-3.5" />
                {capacityText}
              </span>
            )}
          </div>

          {canManage ? (
            !isEditing && (
              <>
                <button
                  type="button"
                  onClick={() => setIsEditing(true)}
                  className="flex items-center gap-1.5 text-xs font-medium bg-accent text-accent-foreground rounded-md px-3 py-1.5 hover:opacity-90 shadow-sm transition-opacity"
                >
                  <Edit2 className="size-3.5" />
                  {t("courseModal.editCourse")}
                </button>
                <button
                  type="button"
                  onClick={openCoursePage}
                  className="text-xs font-medium border border-border rounded-md px-3 py-1.5 hover:bg-muted transition-colors"
                >
                  {t("lessons.manage")}
                </button>
              </>
            )
          ) : (
            <CourseActions
              courseId={courseId}
              title={title}
              price={price}
              relation={relation}
              // the API refuses to sell a course whose teacher was deleted; say why instead of offering it
              purchaseBlocked={
                price > 0 && relation !== "owned" && teacherGone(course.teacherId, teachers)
              }
              canAskToTeach={
                isTeacherRole &&
                !!myTeacher &&
                getTeacherBranches(myTeacher).includes(course.category)
              }
              onOpenPage={openCoursePage}
              onJoin={onJoin}
              onLeave={onLeave}
              notify={notify}
            />
          )}
        </div>

        {isEditing ? (
          <CourseEditForm
            course={course}
            teachers={teachers}
            categories={categories}
            onSaved={(updated) => {
              onSaved(updated);
              setIsEditing(false);
            }}
            onCancel={() => {
              setIsEditing(false);
              setStatus(null);
            }}
            notify={notify}
          />
        ) : (
          <>
            <section>
              <SectionHeading icon={BookOpen}>{t("courseModal.contentTitle")}</SectionHeading>
              <p className="text-sm text-muted-foreground leading-6 whitespace-pre-line break-words [overflow-wrap:anywhere]">
                {course.description || t("courseModal.noDescription", { category })}
              </p>
            </section>
            <CourseRatingCard key={relation} courseId={courseId} />
            <CourseSyllabus courseId={courseId} />
            <InstructorCard course={course} teachers={teachers} />
            {canManage && participants.length > 0 && (
              <ParticipantList participants={participants} />
            )}
          </>
        )}
      </div>
      {status && (
        <div
          role={status.type === "error" ? "alert" : "status"}
          className={`fixed bottom-6 right-6 z-300 flex items-center gap-3 rounded-lg px-5 py-3.5 text-sm font-medium text-white shadow-lg ${
            status.type === "success" ? "bg-success" : "bg-destructive"
          }`}
        >
          {status.type === "success" ? (
            <CheckCircle2 className="w-5 h-5" />
          ) : (
            <AlertCircle className="w-5 h-5" />
          )}
          {status.text}
        </div>
      )}
    </Modal>
  );
}
