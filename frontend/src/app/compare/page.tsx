import type { Metadata } from "next";
import Link from "next/link";
import { Suspense, type ReactNode } from "react";
import { loadComparison } from "@/lib/api/loaders";
import type { Dto } from "@/lib/api/types";
import { compareHref, parseCompareSlugs, rowDiffers, type CompareValue } from "@/lib/compare";
import { formatLength, formatMass, formatRange, formatRate, formatVelocity } from "@/lib/units";
import { AddFirearm } from "./AddFirearm";

export const metadata: Metadata = {
  title: "Compare firearms",
  description: "Specifications of up to four firearms side by side.",
  robots: { index: false }, // endless combinations of the same data
};

export default function ComparePage({ searchParams }: PageProps<"/compare">) {
  return (
    <div className="space-y-4">
      <h1 className="font-serif text-3xl">Compare firearms</h1>
      <Suspense fallback={<p className="text-muted">Loading…</p>}>
        <Comparison searchParams={searchParams} />
      </Suspense>
    </div>
  );
}

const MODES: Record<Dto<"FiringModes">, string> = { SemiAutomatic: "semi-auto", Burst: "burst", Automatic: "automatic" };

type Item = Dto<"CompareItemDto">;

/**
 * Each row: its label, the value it compares (stored metric values, so unit formatting never hides a
 * difference; null for a row that only names the column), and how it shows.
 */
const ROWS: [string, ((i: Item) => CompareValue) | null, (i: Item) => ReactNode][] = [
  ["Variant", null, (i) => i.variantName],
  ["Cartridge", (i) => i.primaryCartridge?.slug, (i) => i.primaryCartridge && <Link href={`/cartridges/${i.primaryCartridge.slug}`}>{i.primaryCartridge.name}</Link>],
  ["Empty weight", (i) => i.specs.weightEmptyG, (i) => i.specs.weightEmptyG && formatMass(i.specs.weightEmptyG)],
  ["Length", (i) => i.specs.overallLengthMm, (i) => i.specs.overallLengthMm && formatLength(i.specs.overallLengthMm)],
  ["Barrel length", (i) => i.specs.barrelLengthMm, (i) => i.specs.barrelLengthMm && formatLength(i.specs.barrelLengthMm)],
  [
    "Rate of fire",
    (i) => i.specs.rateOfFireMinRpm && `${i.specs.rateOfFireMinRpm}-${i.specs.rateOfFireMaxRpm ?? ""}`,
    (i) => i.specs.rateOfFireMinRpm && formatRate(i.specs.rateOfFireMinRpm, i.specs.rateOfFireMaxRpm),
  ],
  ["Muzzle velocity", (i) => i.specs.muzzleVelocityMps, (i) => i.specs.muzzleVelocityMps && formatVelocity(i.specs.muzzleVelocityMps)],
  ["Effective range", (i) => i.specs.effectiveRangeM, (i) => i.specs.effectiveRangeM && formatRange(i.specs.effectiveRangeM)],
  ["Magazine", (i) => i.specs.magazineCapacityStandard, (i) => i.specs.magazineCapacityStandard && `${i.specs.magazineCapacityStandard} rounds`],
  ["Firing modes", (i) => [...i.specs.firingModes].sort().join(","), (i) => i.specs.firingModes.map((m) => MODES[m]).join(", ")],
];

async function Comparison({ searchParams }: { searchParams: PageProps<"/compare">["searchParams"] }) {
  const search = await searchParams;
  const slugs = parseCompareSlugs(search.slugs);
  const diff = search.diff === "1";
  const loaded = slugs.length > 0 ? await loadComparison(slugs.join(",")) : null;

  return (
    <>
      <AddFirearm slugs={slugs} diff={diff} />
      {slugs.length === 0 && <p className="text-muted">Add firearms to see their base variants side by side.</p>}
      {loaded?.status === "missing" && (
        <div className="space-y-1">
          <p>
            One of these firearms could not be found: it may have been renamed, or not be published. Remove it and add it again
            with the search above:
          </p>
          <ul className="flex flex-wrap gap-3">
            {slugs.map((slug) => (
              <li key={slug}>
                <Link href={compareHref(slugs.filter((s) => s !== slug), diff)}>Remove {slug}</Link>
              </li>
            ))}
          </ul>
        </div>
      )}
      {loaded?.status === "ok" && loaded.data.length > 1 && (
        <p className="text-sm">
          Rows where they differ are highlighted.{" "}
          <Link href={compareHref(slugs, !diff)}>{diff ? "Show all rows" : "Show only differences"}</Link>
        </p>
      )}
      {loaded?.status === "ok" && (
        <div className="overflow-x-auto">
          <table className="min-w-full text-sm">
            <thead>
              <tr>
                <th className="w-36" />
                {loaded.data.map((item) => (
                  <th key={item.slug} scope="col" className="px-2 py-1 text-left align-bottom">
                    <Link href={`/firearms/${item.slug}`} className="font-serif text-lg">
                      {item.name}
                    </Link>
                    <Link
                      href={compareHref(slugs.filter((s) => s !== item.slug), diff)}
                      className="ml-2 text-xs font-normal"
                      aria-label={`Remove ${item.name}`}
                    >
                      remove
                    </Link>
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {ROWS.map(([label, compared, show]) => {
                const differs = compared !== null && rowDiffers(loaded.data.map(compared));
                const same = compared !== null && loaded.data.length > 1 && !differs;
                if (same && diff) {
                  return null;
                }

                return (
                  <tr key={label} className={`border-t border-border align-top ${differs ? "bg-surface" : ""} ${same ? "text-muted" : ""}`}>
                    <th scope="row" className="py-1 pr-2 text-left font-semibold">
                      {label}
                      {differs && <span className="sr-only"> (differs)</span>}
                    </th>
                    {loaded.data.map((item) => (
                      <td key={item.slug} className={`px-2 py-1 ${differs ? "font-medium" : ""}`}>
                        {show(item) || <span className="text-muted">—</span>}
                      </td>
                    ))}
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
