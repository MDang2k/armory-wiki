/** /compare?slugs=a,b,c: up to four firearms, in the order given (the API compares at most four). */
export const MAX_COMPARED = 4;

const SLUG = /^[a-z0-9]+(-[a-z0-9]+)*$/;

export function parseCompareSlugs(raw: string | string[] | undefined): string[] {
  const values = (Array.isArray(raw) ? raw : [raw ?? ""]).flatMap((v) => v.split(","));
  return [...new Set(values.map((v) => v.trim()).filter((v) => SLUG.test(v)))].slice(0, MAX_COMPARED);
}

/** The compare URL; `diff` keeps "Show only differences" on (PLAN.md Phase 8c). */
export const compareHref = (slugs: string[], diff = false) =>
  slugs.length === 0 ? "/compare" : `/compare?slugs=${slugs.join(",")}${diff ? "&diff=1" : ""}`;

/** A compared value as the row compares it: missing values count as a value of their own. */
export type CompareValue = string | number | null | undefined;

/**
 * Whether a row tells the firearms apart: two or more columns, and not every value the same. A row where one
 * firearm has a value and another has none differs too.
 */
export function rowDiffers(values: CompareValue[]): boolean {
  return values.length > 1 && new Set(values.map((v) => (v === undefined || v === "" ? null : v))).size > 1;
}
