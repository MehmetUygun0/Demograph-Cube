export type EntityTypeIdentifier = string | number | null;

export interface PromptRequestPayload {
  prompt: string;
}

export interface BackendPromptResponse {
  success: boolean;
  message: string;
  entityType?: EntityTypeIdentifier;
  generatedQuery?: string | null;
  data?: unknown;
}

export type DataShape =
  | "array-of-objects"
  | "single-object"
  | "array-of-primitives"
  | "primitive"
  | "empty";

export interface ExtractedSampleInfo {
  sampleData: unknown;
  shape: DataShape;
  isArray: boolean;
  totalCount: number;
  sampleCount: number;
  fields: string[];
}

export interface VisualizeRequestPayload {
  prompt: string;
  sampleData: unknown;
  shape: DataShape;
  isArray: boolean;
  totalCount: number;
  fields?: string[];
  entityType?: EntityTypeIdentifier;
}

export interface VisualizeResponsePayload {
  success: boolean;
  code: string;
  summary: string;
  title: string;
  error?: string;
}

export type MessageStatus = "loading" | "done" | "error";

export interface ChatMessage {
  id: string;
  role: "user" | "assistant";
  content: string;
  createdAt: string;
  status?: MessageStatus;
  statusText?: string;
  rawData?: unknown;
  visualization?: {
    code: string;
    summary: string;
    title: string;
  };
  error?: string;
}

export interface ChatSession {
  id: string;
  title: string;
  updatedAt: string;
  messages: ChatMessage[];
}

export const ENTITY_TYPE_LABELS: Record<number, { name: string; tr: string }> = {
  0: { name: "CubeBirthdayDayOfYear", tr: "Yılın Günlerine Göre Doğum Günleri" },
  1: { name: "CubeBirthDeathMonthly", tr: "Aylık Doğum ve Vefat İstatistikleri" },
  2: { name: "CubeCityAgeSummary", tr: "İllere ve Cinsiyete Göre Yaş Özeti" },
  3: { name: "CubeCityMigrationSummary", tr: "İllere Göre Göç Özeti" },
  4: { name: "CubeFertilityByYearCity", tr: "Yıl ve İllere Göre Doğurganlık" },
  5: { name: "CubeLifeExpectancy", tr: "Ortalama Yaşam Süresi" },
  6: { name: "CubeMigrationMatrix", tr: "İller Arası Göç Matrisi" },
  7: { name: "CubeNameTrendsByYear", tr: "Yıllara Göre İsim Trendleri" },
  8: { name: "CubeParentAgeByYear", tr: "Yıllara Göre Ebeveyn Olma Yaşı" },
  9: { name: "DimCity", tr: "İl Boyutu" },
  10: { name: "DimDate", tr: "Tarih Boyutu" },
  11: { name: "FactPopulation", tr: "Ana Nüfus Tablosu" },
  12: { name: "VwCityAgeOverall", tr: "İllere Göre Genel Yaş Özeti" },
  13: { name: "VwLifeExpectancySummary", tr: "Yaşam Süresi Genel Özeti" },
  14: { name: "VwPeakBirthDeathSeason", tr: "Doğum ve Vefat Pik Mevsimleri" },
  15: { name: "VwTopNamesByYear", tr: "Yıllara Göre En Popüler İsimler" },
  16: { name: "CubeNameTrendsByYearCity", tr: "İl ve Yıllara Göre İsim Trendleri" },
};

export function resolveEntityLabel(entityType?: EntityTypeIdentifier): string | null {
  if (entityType === null || entityType === undefined || entityType === "") {
    return null;
  }
  if (typeof entityType === "number") {
    return ENTITY_TYPE_LABELS[entityType]?.tr ?? `Tablo #${entityType}`;
  }
  const asNum = Number(entityType);
  if (!Number.isNaN(asNum) && ENTITY_TYPE_LABELS[asNum]) {
    return ENTITY_TYPE_LABELS[asNum].tr;
  }
  const match = Object.values(ENTITY_TYPE_LABELS).find(
    (entry) => entry.name.toLowerCase() === entityType.toLowerCase()
  );
  return match?.tr ?? entityType;
}
