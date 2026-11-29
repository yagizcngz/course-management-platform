import type { LucideIcon } from "lucide-react";
import type { ReactNode } from "react";

/** A section title inside the course modal, with its icon. */
export const SectionHeading = ({
  icon: Icon,
  children,
}: {
  icon: LucideIcon;
  children: ReactNode;
}) => (
  <h3 className="text-sm font-bold text-foreground/80 mb-3 flex items-center gap-2">
    <Icon className="size-4" />
    {children}
  </h3>
);
