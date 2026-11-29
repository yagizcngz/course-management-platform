import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { X } from "lucide-react";
import { Modal, ModalTitle } from "@/components/Modal";
import { CourseTaxonomyFields } from "@/components/CourseTaxonomyFields";
import { useCategories } from "@/hooks/queries";
import { API_BASE, categoryIds, type Teacher } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import {
  emptyExtras,
  extrasBody,
  getTeacherBranches,
  getTeacherFullName,
  getTeachersInBranch,
  parsePrice,
} from "@/lib/courses";
import { dynamicLabel } from "@/lib/dynamicText";

const field =
  "w-full p-2.5 bg-background border border-border rounded-md text-sm outline-none focus:border-foreground transition-colors disabled:opacity-60";

/**
 * The new-course form. With `teachers` the form also picks the instructor among the teachers of the chosen
 * category (admins; `selfId` preselects the signed-in teacher and their first branch). Without it the API
 * makes the signed-in teacher the instructor.
 */
export function CreateCourseModal({
  teachers,
  selfId,
  onClose,
  onCreated,
}: {
  teachers?: Teacher[];
  selfId?: number | null;
  onClose: () => void;
  onCreated: () => void;
}) {
  const { t } = useTranslation();
  const id = useId();
  const { list: categoryList, names: categories } = useCategories();
  const self = teachers?.find((x) => x.id === selfId);
  const [title, setTitle] = useState("");
  const [category, setCategory] = useState(self ? (getTeacherBranches(self)[0] ?? "") : "");
  const [teacherId, setTeacherId] = useState(self ? String(self.id) : "");
  const [subCategory, setSubCategory] = useState("");
  const [level, setLevel] = useState("");
  const [extras, setExtras] = useState(emptyExtras);
  const [capacity, setCapacity] = useState("");
  const [price, setPrice] = useState("");
  const [description, setDescription] = useState("");
  const [busy, setBusy] = useState(false);

  const inCategory = teachers ? getTeachersInBranch(teachers, category) : [];

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!category) return void toast.error(t("courses.errors.categoryRequired"));
    if (teachers && !teacherId) return void toast.error(t("courses.errors.instructorRequired"));
    const parsedPrice = parsePrice(price);
    if (parsedPrice === null) return void toast.error(t("courses.errors.priceInvalid"));

    setBusy(true);
    try {
      const response = await fetch(`${API_BASE}/api/courses`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({
          title,
          categoryId: categoryIds(categoryList, [category])[0] ?? 0,
          subCategory: subCategory || null,
          level: level || null,
          ...extrasBody(extras),
          ...(teachers ? { teacherId: Number(teacherId) } : {}),
          maxCapacity: Number(capacity) || 0,
          price: parsedPrice,
          description,
        }),
      });
      if (!response.ok) {
        toast.error(await readError(response, t("courses.errors.createFailed")));
        return;
      }
      toast.success(t("courses.errors.createSuccess"));
      onCreated();
    } catch {
      toast.error(t("courses.errors.serverError"));
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal onClose={onClose} className="p-6">
      <button
        type="button"
        onClick={onClose}
        aria-label={t("common.close")}
        className="absolute top-4 right-4 text-muted-foreground hover:text-foreground transition-colors"
      >
        <X className="size-5" />
      </button>
      <ModalTitle className="text-xl font-bold mb-6 tracking-tight">
        {t("courses.createCourseTitle")}
      </ModalTitle>

      <form onSubmit={submit} className="space-y-4">
        <div className="space-y-1.5">
          <label htmlFor={`${id}-title`} className="text-sm font-medium">
            {t("courses.courseName")}
          </label>
          <input
            id={`${id}-title`}
            type="text"
            required
            maxLength={200}
            className={field}
            value={title}
            onChange={(e) => setTitle(e.target.value)}
          />
        </div>

        <div className={teachers ? "grid grid-cols-2 gap-4" : ""}>
          <div className="space-y-1.5">
            <label htmlFor={`${id}-category`} className="text-sm font-medium">
              {t("courses.category")}
            </label>
            <select
              id={`${id}-category`}
              required
              value={category}
              onChange={(e) => {
                const next = e.target.value;
                setCategory(next);
                // the instructor must teach the new category
                if (
                  teachers &&
                  !getTeachersInBranch(teachers, next).some((x) => String(x.id) === teacherId)
                )
                  setTeacherId("");
              }}
              className={field}
            >
              <option value="" disabled>
                {t("courses.selectCategory")}
              </option>
              {categories.map((c) => (
                <option key={c} value={c}>
                  {dynamicLabel("categories", c)}
                </option>
              ))}
            </select>
          </div>
          {teachers && (
            <div className="space-y-1.5">
              <label htmlFor={`${id}-teacher`} className="text-sm font-medium">
                {t("courses.instructor")}
              </label>
              <select
                id={`${id}-teacher`}
                required
                value={teacherId}
                onChange={(e) => setTeacherId(e.target.value)}
                disabled={!category}
                className={field}
              >
                <option value="" disabled>
                  {category ? t("courses.selectInstructor") : t("courses.selectCategoryFirst")}
                </option>
                {inCategory.map((x) => (
                  <option key={x.id} value={x.id}>
                    {getTeacherFullName(x)}
                  </option>
                ))}
              </select>
            </div>
          )}
        </div>

        <CourseTaxonomyFields
          category={category}
          subCategory={subCategory}
          onSubCategoryChange={setSubCategory}
          level={level}
          onLevelChange={setLevel}
          extras={extras}
          onExtrasChange={setExtras}
          selectClassName={field}
        />

        <div className="grid grid-cols-2 gap-4">
          <div className="space-y-1.5">
            <label htmlFor={`${id}-capacity`} className="text-sm font-medium">
              {t("courses.capacity")}
            </label>
            <input
              id={`${id}-capacity`}
              type="number"
              min="1"
              max="1000"
              required
              className={field}
              value={capacity}
              onChange={(e) => setCapacity(e.target.value)}
            />
          </div>
          <div className="space-y-1.5">
            <label htmlFor={`${id}-price`} className="text-sm font-medium">
              {t("courses.price")}
            </label>
            <input
              id={`${id}-price`}
              type="number"
              min="0"
              step="0.01"
              required
              className={field}
              value={price}
              onChange={(e) => setPrice(e.target.value)}
            />
          </div>
        </div>

        <div className="space-y-1.5">
          <label htmlFor={`${id}-description`} className="text-sm font-medium">
            {t("courses.description")}
          </label>
          <textarea
            id={`${id}-description`}
            rows={3}
            maxLength={20000}
            placeholder={t("courses.descriptionPlaceholder")}
            className={`${field} resize-none`}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </div>

        <div className="pt-4 flex gap-3">
          <button
            type="button"
            onClick={onClose}
            className="flex-1 py-2.5 px-4 bg-muted text-muted-foreground text-sm font-medium hover:bg-muted/80 rounded-md transition-colors"
          >
            {t("courses.cancel")}
          </button>
          <button
            type="submit"
            disabled={busy}
            className="flex-1 py-2.5 px-4 bg-foreground text-background text-sm font-medium hover:opacity-90 rounded-md transition-opacity disabled:opacity-60"
          >
            {t("courses.save")}
          </button>
        </div>
      </form>
    </Modal>
  );
}
