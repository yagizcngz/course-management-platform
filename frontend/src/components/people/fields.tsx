import { useId, type InputHTMLAttributes } from "react";
import { useTranslation } from "react-i18next";
import { dynamicLabel } from "@/lib/dynamicText";

export const inputClass =
  "w-full p-2.5 bg-background border border-border rounded-md text-sm outline-none focus:border-foreground transition-colors";

type TextFieldProps = Omit<InputHTMLAttributes<HTMLInputElement>, "onChange" | "value"> & {
  label: string;
  value: string;
  onChange: (v: string) => void;
  multiline?: boolean;
};

/** Label tied to its control; a required field shows the app's own "required" message. */
export function TextField({ label, value, onChange, multiline, ...rest }: TextFieldProps) {
  const { t } = useTranslation();
  const id = useId();
  return (
    <div className="space-y-1.5">
      <label htmlFor={id} className="text-sm font-medium">
        {label}
      </label>
      {multiline ? (
        <textarea
          id={id}
          rows={3}
          placeholder={rest.placeholder}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          className={`${inputClass} resize-none`}
        />
      ) : (
        <input
          id={id}
          {...rest}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          onInvalid={(e) => {
            // a malformed address keeps the browser's message plus the title hint
            if (e.currentTarget.validity.valueMissing)
              e.currentTarget.setCustomValidity(t("validation.required"));
          }}
          onInput={(e) => e.currentTarget.setCustomValidity("")}
          className={inputClass}
        />
      )}
    </div>
  );
}

/** Teacher-only: the categories a teacher may teach in. */
export function BranchPicker({
  names,
  selected,
  onChange,
  legend,
  warning,
  className,
}: {
  names: string[];
  selected: string[];
  onChange: (next: string[]) => void;
  legend: string;
  warning: string;
  className: string;
}) {
  return (
    <fieldset className="space-y-1.5 min-w-0">
      <legend className="text-sm font-medium">{legend}</legend>
      <div className={`grid gap-2 mt-2 ${className}`}>
        {names.map((c) => (
          <label
            key={c}
            className="flex items-center gap-2 text-sm bg-background p-2 rounded-md cursor-pointer hover:bg-muted transition-colors"
          >
            <input
              type="checkbox"
              checked={selected.includes(c)}
              onChange={(e) =>
                onChange(e.target.checked ? [...selected, c] : selected.filter((b) => b !== c))
              }
              className="rounded text-foreground focus:ring-foreground"
            />
            {dynamicLabel("categories", c)}
          </label>
        ))}
      </div>
      <p className="text-2xs text-muted-foreground">{warning}</p>
    </fieldset>
  );
}
