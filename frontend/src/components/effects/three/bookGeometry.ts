// Book geometry shared by BookScene and its test (scripts/bookGeometry.test.ts).
export const SEG = 28;
export const W = 1.6; // page width, spine to edge
export const SHEET = 0.004; // gap between resting sheets
// The one bookmark ribbon lies on the recto of its spread b (the front of sheet b, or the last
// page), beside the hinge, RIB_UP off the paper: half way to the next sheet, so the sheets that
// close over spread b cover it and only the end hanging past the tail edge shows.
// It sits inside the sheet's first segment, so it follows that segment through a turn exactly.
export const RIB_W = 0.044;
export const RIB_GAP = 0.008; // from the hinge to the ribbon's near edge
export const RIB_UP = SHEET / 2;
