import { afterEach, expect, test } from "vitest";
import { render, screen } from "@testing-library/react";
import i18n from "@/i18n";
import { Dialog, DialogContent, DialogDescription, DialogTitle } from "./dialog";
import { Sheet, SheetContent, SheetDescription, SheetTitle } from "./sheet";

afterEach(() => i18n.changeLanguage("en"));

// the shadcn originals label the close button "Close" in every language
test("dialog and sheet close buttons are labelled in the reader's language", async () => {
  await i18n.changeLanguage("tr");
  const close = i18n.t("common.close");
  expect(close).not.toBe("Close");

  render(
    <Dialog open>
      <DialogContent>
        <DialogTitle>a</DialogTitle>
        <DialogDescription>b</DialogDescription>
      </DialogContent>
    </Dialog>,
  );
  expect(screen.getByRole("button", { name: close })).not.toBeNull();
});

test("the sheet close button is labelled in the reader's language too", async () => {
  await i18n.changeLanguage("tr");
  render(
    <Sheet open>
      <SheetContent>
        <SheetTitle>a</SheetTitle>
        <SheetDescription>b</SheetDescription>
      </SheetContent>
    </Sheet>,
  );
  expect(screen.getByRole("button", { name: i18n.t("common.close") })).not.toBeNull();
});
