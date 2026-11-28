import { describe, expect, it } from "vitest";
import { compareHref, parseCompareSlugs, rowDiffers } from "./compare";

describe("parseCompareSlugs", () => {
  it("keeps the order, drops duplicates and invalid slugs, and stops at four", () => {
    expect(parseCompareSlugs("ak-47,m16,ak-47,Bad Slug,m14,sks,akm")).toEqual(["ak-47", "m16", "m14", "sks"]);
    expect(parseCompareSlugs(["ak-47", "m1-garand"])).toEqual(["ak-47", "m1-garand"]);
    expect(parseCompareSlugs(undefined)).toEqual([]);
  });

  it("builds the URL back", () => {
    expect(compareHref(["ak-47", "m16"])).toBe("/compare?slugs=ak-47,m16");
    expect(compareHref([])).toBe("/compare");
    expect(compareHref(["ak-47", "m16"], true)).toBe("/compare?slugs=ak-47,m16&diff=1");
  });
});

describe("rowDiffers", () => {
  it.each([
    [[3100, 3100], false],
    [[3100, 3470], true],
    [["7-62x39mm", "7-62x39mm", "7-62x39mm"], false],
    [[30, null], true],
    [[null, undefined, ""], false],
    [[3100], false],
    [[], false],
  ] as const)("%j differs: %s", (values, differs) => {
    expect(rowDiffers([...values])).toBe(differs);
  });
});
