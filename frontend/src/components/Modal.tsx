import { useState, type ReactNode } from "react";
import * as DialogPrimitive from "@radix-ui/react-dialog";
import { cn } from "@/lib/utils";

/**
 * Centred card over a blurred backdrop, open while mounted; Radix adds the dialog role, focus trap,
 * Escape and outside-click close.
 */
export function Modal({
  onClose,
  className,
  children,
}: {
  onClose: () => void;
  className?: string;
  children: ReactNode;
}) {
  // no Dialog.Trigger here, so Radix would drop focus on <body>; send it back to what opened the modal
  const [opener] = useState(() =>
    typeof document === "undefined" ? null : (document.activeElement as HTMLElement | null),
  );
  return (
    <DialogPrimitive.Root open onOpenChange={(o) => !o && onClose()}>
      <DialogPrimitive.Portal>
        {/* Content sits inside the overlay so flex centring needs no transform (fixed children stay viewport-fixed) */}
        <DialogPrimitive.Overlay
          data-lenis-prevent
          className="fixed inset-0 z-200 bg-background/80 backdrop-blur-sm flex items-center justify-center p-4 animate-in fade-in duration-200"
        >
          <DialogPrimitive.Content
            data-lenis-prevent
            aria-describedby={undefined}
            onCloseAutoFocus={(e) => {
              e.preventDefault();
              opener?.focus();
            }}
            className={cn(
              "bg-card border border-border rounded-xl shadow-lg w-full max-w-md max-h-[90vh] overflow-y-auto relative animate-in zoom-in-95 duration-200 focus:outline-none",
              className,
            )}
          >
            {children}
          </DialogPrimitive.Content>
        </DialogPrimitive.Overlay>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  );
}

/** The modal's accessible name; renders an h2 with the caller's classes. */
export const ModalTitle = DialogPrimitive.Title;
