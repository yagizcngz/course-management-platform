import { useId, useState, type ChangeEvent } from "react";
import { Link2, Upload } from "lucide-react";
import { useTranslation } from "react-i18next";
import { CourseTaxonomyFields } from "@/components/CourseTaxonomyFields";
import { TextField, inputClass } from "@/components/people/fields";
import { useCategories } from "@/hooks/queries";
import { API_BASE, categoryIds, type Course, type PublicTeacher, type Teacher } from "@/lib/api";
import { authHeaders, readError, uploadHeaders } from "@/lib/auth";
import {
  extrasBody,
  extrasOf,
  getCourseImage,
  getTeacherFullName,
  getTeachersInBranch,
  parsePrice,
  resolveImageSrc,
} from "@/lib/courses";

type Notify = (type: "success" | "error", text: string) => void;

/** The course edit form (admins and the course's teacher); saves with PUT /api/courses/{id}. */
export function CourseEditForm({
  course,
  teachers,
  categories,
  onSaved,
  onCancel,
  notify,
}: {
  course: Course;
  teachers: (Teacher | PublicTeacher)[];
  categories: string[];
  onSaved: (updated: Course) => void;
  onCancel: () => void;
  notify: Notify;
}) {
  const { t } = useTranslation();
  const { list: categoryList } = useCategories();
  const categoryId = useId();
  const teacherSelectId = useId();
  const [title, setTitle] = useState(course.title || "");
  const [category, setCategory] = useState(course.category || "");
  const [subCategory, setSubCategory] = useState(course.subCategory ?? "");
  const [level, setLevel] = useState(course.level ?? "");
  const [extras, setExtras] = useState(() => extrasOf(course));
  const [price, setPrice] = useState(String(course.price ?? ""));
  const [capacity, setCapacity] = useState(String(course.maxCapacity ?? ""));
  // The course's teacher may have changed branch elsewhere (Teachers page); a teacher no longer in this
  // category starts unselected, so saving untouched cannot send a teacher the picker does not show.
  const [teacherId, setTeacherId] = useState(() => {
    const current = course.teacherId != null ? String(course.teacherId) : "";
    return getTeachersInBranch(teachers, course.category || "").some(
      (m) => String(m.id) === current,
    )
      ? current
      : "";
  });
  const [description, setDescription] = useState(course.description || "");
  const [imageUrl, setImageUrl] = useState(course.imageUrl || "");
  const [imageMode, setImageMode] = useState<"upload" | "link">("upload");
  const [uploading, setUploading] = useState(false);
  const [saving, setSaving] = useState(false);

  // the instructor picker lists only teachers in the chosen category's branch
  const teachersInCategory = getTeachersInBranch(teachers, category);

  const changeCategory = (next: string) => {
    setCategory(next);
    if (!getTeachersInBranch(teachers, next).some((m) => String(m.id) === teacherId))
      setTeacherId("");
  };

  const uploadImage = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    if (file.size > 20_000_000) {
      notify("error", t("courseModal.errors.uploadFailed"));
      return;
    }
    setUploading(true);
    try {
      const formData = new FormData();
      formData.append("file", file);
      const res = await fetch(`${API_BASE}/api/uploads/course-image`, {
        method: "POST",
        headers: uploadHeaders(),
        body: formData,
      });
      if (res.ok) setImageUrl((await res.json()).url);
      else notify("error", await readError(res, t("courseModal.errors.uploadFailed")));
    } catch {
      notify("error", t("courseModal.errors.serverError"));
    } finally {
      setUploading(false);
      // lets the same file be picked again
      e.target.value = "";
    }
  };

  const save = async () => {
    if (!title.trim()) return notify("error", t("courseModal.errors.titleEmpty"));
    if (!category) return notify("error", t("courseModal.errors.categoryEmpty"));
    if (!teacherId) return notify("error", t("courseModal.errors.instructorEmpty"));
    const priceToSend = parsePrice(price);
    if (priceToSend === null) return notify("error", t("courses.errors.priceInvalid"));

    setSaving(true);
    try {
      const body = {
        title,
        categoryId: categoryIds(categoryList, [category])[0] ?? 0,
        subCategory: subCategory || null,
        level: level || null,
        ...extrasBody(extras),
        teacherId: Number(teacherId),
        maxCapacity: Number(capacity) || 0,
        price: priceToSend,
        description,
        imageUrl,
      };
      const res = await fetch(`${API_BASE}/api/courses/${course.id}`, {
        method: "PUT",
        headers: authHeaders(),
        body: JSON.stringify(body),
      });
      if (!res.ok)
        return notify("error", await readError(res, t("courseModal.errors.updateFailed")));
      // the API names the teacher from its row; shown here until the list reloads
      const selected = teachers.find((m) => String(m.id) === teacherId);
      onSaved({
        ...course,
        ...body,
        category,
        teacherName: selected ? getTeacherFullName(selected) : null,
      });
      notify("success", t("courseModal.errors.updateSuccess"));
    } catch {
      notify("error", t("courseModal.errors.serverError"));
    } finally {
      setSaving(false);
    }
  };

  const modeButton = (mode: "upload" | "link") =>
    `flex-1 flex items-center justify-center gap-1.5 py-2 text-xs font-medium rounded-md border transition-colors ${
      imageMode === mode
        ? "border-foreground bg-foreground/5"
        : "border-border hover:bg-foreground/5"
    }`;

  return (
    <div className="space-y-4 border-t border-border pt-6">
      <fieldset className="space-y-1.5">
        <legend className="text-sm font-medium mb-1.5">{t("courseModal.photoLabel")}</legend>
        <div className="flex gap-4">
          <div className="size-20 rounded-md overflow-hidden bg-muted border border-border shrink-0">
            <img
              src={imageUrl ? resolveImageSrc(imageUrl) : getCourseImage(course)}
              alt={t("courseModal.preview")}
              className="w-full h-full object-cover"
            />
          </div>
          <div className="flex-1 space-y-2 min-w-0">
            <div className="flex gap-2">
              <button
                type="button"
                aria-pressed={imageMode === "upload"}
                onClick={() => setImageMode("upload")}
                className={modeButton("upload")}
              >
                <Upload className="size-3.5" />
                {t("courseModal.uploadFile")}
              </button>
              <button
                type="button"
                aria-pressed={imageMode === "link"}
                onClick={() => setImageMode("link")}
                className={modeButton("link")}
              >
                <Link2 className="size-3.5" />
                {t("courseModal.pasteLink")}
              </button>
            </div>

            {imageMode === "upload" ? (
              <label className="flex items-center justify-center gap-2 py-2 px-3 text-xs font-medium border border-dashed border-border rounded-md cursor-pointer hover:bg-foreground/5 focus-within:ring-2 focus-within:ring-ring transition-colors">
                {uploading ? t("courseModal.uploading") : t("courseModal.chooseFromPc")}
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/gif,image/webp"
                  className="sr-only"
                  disabled={uploading}
                  onChange={uploadImage}
                />
              </label>
            ) : (
              <input
                type="url"
                aria-label={t("courseModal.pasteLink")}
                value={imageUrl}
                onChange={(e) => setImageUrl(e.target.value)}
                placeholder="https://ornek.com/fotograf.jpg"
                className={inputClass}
              />
            )}

            {imageUrl && (
              <button
                type="button"
                onClick={() => setImageUrl("")}
                className="text-2xs font-mono text-muted-foreground hover:text-destructive transition-colors"
              >
                {t("courseModal.removePhoto")}
              </button>
            )}
          </div>
        </div>
      </fieldset>

      <TextField label={t("courseModal.courseName")} value={title} onChange={setTitle} />

      <div className="grid grid-cols-2 gap-4">
        <div className="space-y-1.5">
          <label htmlFor={categoryId} className="text-sm font-medium">
            {t("courseModal.category")}
          </label>
          <select
            id={categoryId}
            value={category}
            onChange={(e) => changeCategory(e.target.value)}
            className={inputClass}
          >
            <option value="" disabled>
              {t("courses.selectCategory")}
            </option>
            {/* a deleted category the course still has stays selectable */}
            {category && !categories.includes(category) && (
              <option value={category}>{category}</option>
            )}
            {categories.map((b) => (
              <option key={b} value={b}>
                {b}
              </option>
            ))}
          </select>
        </div>
        <div className="space-y-1.5">
          <label htmlFor={teacherSelectId} className="text-sm font-medium">
            {t("courseModal.instructor")}
          </label>
          <select
            id={teacherSelectId}
            value={teacherId}
            onChange={(e) => setTeacherId(e.target.value)}
            disabled={!category}
            className={`${inputClass} disabled:opacity-60`}
          >
            <option value="" disabled>
              {!category
                ? t("courseModal.firstSelectCategory")
                : teachersInCategory.length === 0
                  ? t("courseModal.noTeacherInBranch")
                  : t("courseModal.selectInstructor")}
            </option>
            {teachersInCategory.map((m) => (
              <option key={m.id} value={m.id}>
                {getTeacherFullName(m)}
              </option>
            ))}
          </select>
          <p className="text-2xs text-muted-foreground">
            {t("courseModal.onlyTeachersInBranch", {
              category: category || t("courseModal.selectCategory"),
            })}
          </p>
        </div>
      </div>

      <CourseTaxonomyFields
        category={category}
        subCategory={subCategory}
        onSubCategoryChange={setSubCategory}
        level={level}
        onLevelChange={setLevel}
        extras={extras}
        onExtrasChange={setExtras}
        selectClassName={inputClass}
      />

      <div className="grid grid-cols-2 gap-4">
        <TextField
          type="number"
          min="1"
          label={t("courseModal.capacity")}
          value={capacity}
          onChange={setCapacity}
        />
        <TextField
          type="number"
          min="0"
          step="0.01"
          label={t("courseModal.price")}
          value={price}
          onChange={setPrice}
        />
      </div>

      <TextField
        multiline
        label={t("courseModal.courseContent")}
        placeholder={t("courseModal.courseContentPlaceholder")}
        value={description}
        onChange={setDescription}
      />

      <div className="flex gap-3 pt-2">
        <button
          type="button"
          onClick={onCancel}
          disabled={saving}
          className="flex-1 py-2.5 px-4 bg-muted text-muted-foreground text-sm font-medium hover:bg-muted/80 rounded-md transition-colors disabled:opacity-60"
        >
          {t("courseModal.cancel")}
        </button>
        <button
          type="button"
          onClick={save}
          disabled={saving || uploading}
          className="flex-1 py-2.5 px-4 bg-foreground text-background text-sm font-medium hover:opacity-90 rounded-md transition-opacity disabled:opacity-60"
        >
          {saving ? t("courseModal.saving") : t("courseModal.save")}
        </button>
      </div>
    </div>
  );
}
