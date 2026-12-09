import type { ExtractedSampleInfo } from "@/types/chat";

function isPlainObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

/**
 * Gelen JSON verisinden (dizi veya tekil nesne) AI'a gönderilecek
 * en fazla ilk 2 örneği ve alan listesini çıkarır.
 */
export function extractJsonSample(rawData: unknown): ExtractedSampleInfo {
  if (rawData === null || rawData === undefined) {
    return {
      sampleData: [],
      shape: "empty",
      isArray: false,
      totalCount: 0,
      sampleCount: 0,
      fields: [],
    };
  }

  if (Array.isArray(rawData)) {
    const totalCount = rawData.length;
    if (totalCount === 0) {
      return {
        sampleData: [],
        shape: "empty",
        isArray: true,
        totalCount: 0,
        sampleCount: 0,
        fields: [],
      };
    }

    const firstTwo = rawData.slice(0, 2);
    const hasObject = firstTwo.some((item) => isPlainObject(item));

    if (hasObject) {
      const fieldSet = new Set<string>();
      for (const item of firstTwo) {
        if (isPlainObject(item)) {
          for (const key of Object.keys(item)) {
            fieldSet.add(key);
          }
        }
      }
      return {
        sampleData: firstTwo,
        shape: "array-of-objects",
        isArray: true,
        totalCount,
        sampleCount: firstTwo.length,
        fields: Array.from(fieldSet),
      };
    }

    return {
      sampleData: firstTwo,
      shape: "array-of-primitives",
      isArray: true,
      totalCount,
      sampleCount: firstTwo.length,
      fields: [],
    };
  }

  if (isPlainObject(rawData)) {
    return {
      sampleData: rawData,
      shape: "single-object",
      isArray: false,
      totalCount: 1,
      sampleCount: 1,
      fields: Object.keys(rawData),
    };
  }

  return {
    sampleData: rawData,
    shape: "primitive",
    isArray: false,
    totalCount: 1,
    sampleCount: 1,
    fields: [],
  };
}

export interface TimeSeriesSchema {
  xKey: string;
  yKey: string;
  periodLabel: string;
}

const YEAR_FIELD_PATTERNS = [
  /^year$/i,
  /year$/i,
  /^yil$/i,
  /yil$/i,
  /^yıl$/i,
  /yıl$/i,
  /^decade$/i,
];

const GENERAL_TIME_FIELD_PATTERNS = [
  /^date$/i,
  /date$/i,
  /^tarih$/i,
  /tarih$/i,
  /^month(name)?$/i,
  /month$/i,
  /^ay$/i,
  /^period$/i,
  /^donem$/i,
  /^dönem$/i,
];

const NON_METRIC_NUMERIC_PATTERNS = [
  /^id$/i,
  /id$/i,
  /^rank$/i,
  /rank$/i,
  /^eventmonth$/i,
  /^month$/i,
  /^day$/i,
  /^quarter$/i,
];

/**
 * Gelen ilk 2 JSON örneği üzerinden verinin zaman serisi olup olmadığını
 * sunucu tarafında (0 token maliyetle) tespit eder.
 */
export function detectTimeSeriesSchema(
  sampleData: unknown,
  totalCount: number
): TimeSeriesSchema | null {
  if (!Array.isArray(sampleData) || sampleData.length === 0 || totalCount < 4) {
    return null;
  }

  const objects = sampleData.filter(isPlainObject);
  if (objects.length === 0) {
    return null;
  }

  const keys = Object.keys(objects[0]);
  if (keys.length < 2) {
    return null;
  }

  // 1. Önce yıl alanlarını, yoksa diğer zaman alanlarını ara
  let xKey: string | undefined = keys.find((k) =>
    YEAR_FIELD_PATTERNS.some((pattern) => pattern.test(k))
  );
  const isYearKey = Boolean(xKey);

  if (!xKey) {
    xKey = keys.find((k) =>
      GENERAL_TIME_FIELD_PATTERNS.some((pattern) => pattern.test(k))
    );
  }

  if (!xKey) {
    return null;
  }

  // 2. Zaman alanı dışındaki sayısal metrik alanını bul
  const numericCandidates = keys.filter((k) => {
    if (k === xKey) return false;
    return objects.some(
      (row) => typeof row[k] === "number" && Number.isFinite(row[k] as number)
    );
  });

  if (numericCandidates.length === 0) {
    return null;
  }

  const preferredMetric =
    numericCandidates.find(
      (k) =>
        !YEAR_FIELD_PATTERNS.some((p) => p.test(k)) &&
        !NON_METRIC_NUMERIC_PATTERNS.some((p) => p.test(k))
    ) ?? numericCandidates[0];

  return {
    xKey,
    yKey: preferredMetric,
    periodLabel: isYearKey ? "Toplam yıl" : "Toplam dönem",
  };
}
