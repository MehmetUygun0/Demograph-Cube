"use client";

import React, { useMemo, useState } from "react";
import {
  ArrowUpDown,
  BarChart3,
  Search,
  Table2,
  TrendingDown,
  TrendingUp,
} from "lucide-react";
import TrendComposedChart from "@/components/TrendComposedChart";

export interface TimeSeriesDashboardProps {
  data: unknown;
  xKey: string;
  yKey: string;
  title?: string;
  subtitle?: string;
  periodLabel?: string;
}

const FIELD_LABELS_TR: Record<string, string> = {
  year: "Yıl",
  birthyear: "Doğum Yılı",
  eventyear: "Yıl",
  deathyear: "Vefat Yılı",
  firstbirthyear: "İlk Doğum Yılı",
  motherbirthyear: "Anne Doğum Yılı",
  eventmonth: "Ay No",
  month: "Ay",
  monthname: "Ay",
  season: "Mevsim",
  date: "Tarih",
  gender: "Cinsiyet",
  name: "İsim",
  firstname: "İsim",
  cityname: "İl",
  addresscity: "İkamet İli",
  homelandcity: "Memleket İli",
  count: "Kişi Sayısı",
  totalcount: "Toplam Kişi",
  personcount: "Kişi Sayısı",
  alivecount: "Hayatta Olan",
  deceasedcount: "Vefat Eden",
  birthcount: "Doğum Sayısı",
  deathcount: "Vefat Sayısı",
  avgageyears: "Ortalama Yaş",
  avglifespanyears: "Ortalama Yaşam Süresi",
  avgmotherage: "Ortalama Anne Yaşı",
  avgfatherage: "Ortalama Baba Yaşı",
  avgchildrencount: "Ortalama Çocuk Sayısı",
  avgchildcount: "Ortalama Çocuk Sayısı",
  netmigration: "Net Göç",
  inmigrationcount: "Gelen Göç",
  outmigrationcount: "Giden Göç",
  rank: "Sıra",
};

function translateKey(key: string): string {
  const lower = key.toLowerCase();
  if (FIELD_LABELS_TR[lower]) {
    return FIELD_LABELS_TR[lower];
  }
  return key
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .replace(/_/g, " ")
    .replace(/^\w/, (c) => c.toUpperCase());
}

function isAverageMetric(key: string): boolean {
  const lower = key.toLowerCase();
  return (
    lower.includes("avg") ||
    lower.includes("ort") ||
    lower.includes("pct") ||
    lower.includes("oran") ||
    lower.includes("rate") ||
    lower.includes("ratio")
  );
}

function isExcludedMetricKey(key: string, xKey: string): boolean {
  if (key === xKey) return true;
  const lower = key.toLowerCase();
  return (
    lower === "id" ||
    lower.endsWith("id") ||
    lower === "eventmonth" ||
    lower === "month" ||
    lower === "year" ||
    lower.endsWith("year") ||
    lower === "rank"
  );
}

function formatNumberTr(value: number, key: string): string {
  const isAvg = isAverageMetric(key);
  if (key.toLowerCase().includes("pct") || key.toLowerCase().includes("oran")) {
    return `%${value.toLocaleString("tr-TR", { maximumFractionDigits: 2 })}`;
  }
  return value.toLocaleString("tr-TR", {
    maximumFractionDigits: isAvg ? 2 : 0,
  });
}

function toSafeString(value: unknown): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "string") return value;
  if (typeof value === "number" || typeof value === "boolean" || typeof value === "bigint") {
    return String(value);
  }
  if (typeof value === "object") {
    try {
      return JSON.stringify(value);
    } catch {
      return "";
    }
  }
  return "";
}

function formatCell(value: unknown, key: string): string {
  if (value === null || value === undefined) return "—";
  if (typeof value === "number") {
    if (key.toLowerCase().includes("year") || key.toLowerCase() === "yil") {
      return String(value);
    }
    return formatNumberTr(value, key);
  }
  if (typeof value === "boolean") return value ? "Evet" : "Hayır";
  return toSafeString(value);
}

export default function TimeSeriesDashboard({
  data,
  xKey,
  yKey,
  title = "Yıllara Göre Trend",
  subtitle,
  periodLabel = "Toplam yıl",
}: Readonly<TimeSeriesDashboardProps>) {
  const rows = useMemo<Record<string, unknown>[]>(() => {
    let list: unknown[] = [];
    if (Array.isArray(data)) {
      list = data;
    } else if (data && typeof data === "object") {
      list = [data];
    }
    return list.filter((item): item is Record<string, unknown> =>
      Boolean(item && typeof item === "object")
    );
  }, [data]);

  const columns = useMemo(() => {
    const set = new Set<string>();
    for (const r of rows.slice(0, 20)) {
      Object.keys(r).forEach((k) => set.add(k));
    }
    return Array.from(set);
  }, [rows]);

  const metricKeys = useMemo(() => {
    const nums = columns.filter(
      (col) =>
        !isExcludedMetricKey(col, xKey) &&
        rows.some((r) => typeof r[col] === "number" && Number.isFinite(r[col] as number))
    );
    if (nums.length > 0) {
      return nums.includes(yKey) ? [yKey, ...nums.filter((k) => k !== yKey)] : nums;
    }
    return [yKey];
  }, [columns, rows, xKey, yKey]);

  const [selectedMetric, setSelectedMetric] = useState<string>(yKey);
  const [search, setSearch] = useState("");
  const [sortCol, setSortCol] = useState<string | null>(null);
  const [sortAsc, setSortAsc] = useState(false);

  const activeMetric = metricKeys.includes(selectedMetric)
    ? selectedMetric
    : metricKeys[0];

  // Aynı zaman noktası (ör. aynı yıl, farklı cinsiyet/ay) birden fazla satırda varsa grafik için grupla
  const chartData = useMemo(() => {
    const avgMode = isAverageMetric(activeMetric);
    const grouped = new Map<string, { label: unknown; sum: number; count: number }>();

    for (const row of rows) {
      const rawX = row[xKey];
      const keyStr = toSafeString(rawX);
      const val = Number(row[activeMetric] ?? 0);
      if (!Number.isFinite(val)) continue;

      const existing = grouped.get(keyStr);
      if (existing) {
        existing.sum += val;
        existing.count += 1;
      } else {
        grouped.set(keyStr, { label: rawX, sum: val, count: 1 });
      }
    }

    const result = Array.from(grouped.values()).map((entry) => ({
      [xKey]: entry.label,
      [activeMetric]: avgMode ? entry.sum / entry.count : entry.sum,
    }));

    // Sayısal yıllarsa kronolojik sırala
    const allNumericX = result.every(
      (item) => typeof item[xKey] === "number" || /^\d{4}$/.test(toSafeString(item[xKey]))
    );
    if (allNumericX) {
      result.sort((a, b) => Number(a[xKey]) - Number(b[xKey]));
    }

    return result;
  }, [rows, xKey, activeMetric]);

  const stats = useMemo(() => {
    if (chartData.length === 0) {
      return null;
    }
    const avgMode = isAverageMetric(activeMetric);
    let sum = 0;
    let maxRow = chartData[0];
    let minRow = chartData[0];

    for (const r of chartData) {
      const v = Number(r[activeMetric] ?? 0);
      sum += v;
      if (v > Number(maxRow[activeMetric] ?? 0)) maxRow = r;
      if (v < Number(minRow[activeMetric] ?? 0)) minRow = r;
    }

    const avg = sum / chartData.length;
    return {
      totalOrAvg: avgMode ? avg : sum,
      totalLabel: avgMode ? "Genel Ortalama" : `Toplam ${translateKey(activeMetric)}`,
      avg,
      maxVal: Number(maxRow[activeMetric] ?? 0),
      maxPeriod: String(maxRow[xKey] ?? ""),
      minVal: Number(minRow[activeMetric] ?? 0),
      minPeriod: String(minRow[xKey] ?? ""),
    };
  }, [chartData, activeMetric, xKey]);

  const filteredRows = useMemo(() => {
    const q = search.trim().toLowerCase();
    let list = q
      ? rows.filter((row) =>
          columns.some((col) =>
            String(row[col] ?? "")
              .toLowerCase()
              .includes(q)
          )
        )
      : rows;

    if (sortCol) {
      list = [...list].sort((a, b) => {
        const av = a[sortCol];
        const bv = b[sortCol];
        if (typeof av === "number" && typeof bv === "number") {
          return sortAsc ? av - bv : bv - av;
        }
        return sortAsc
          ? String(av ?? "").localeCompare(String(bv ?? ""), "tr")
          : String(bv ?? "").localeCompare(String(av ?? ""), "tr");
      });
    }
    return list;
  }, [rows, columns, search, sortCol, sortAsc]);

  if (rows.length === 0) {
    return (
      <div className="rounded-2xl border border-slate-200/80 bg-white p-8 text-center text-sm text-slate-500 dark:border-zinc-800 dark:bg-[#1e1f20] dark:text-zinc-400">
        Görüntülenecek veri bulunamadı.
      </div>
    );
  }

  const metricLabel = translateKey(activeMetric);

  return (
    <div className="space-y-5">
      {/* Özet KPI Kartları */}
      {stats && (
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div className="rounded-2xl border border-slate-200/80 bg-white p-4 dark:border-zinc-800 dark:bg-[#1e1f20]">
            <div className="flex items-center justify-between text-xs text-slate-500 dark:text-zinc-400">
              <span className="truncate">{stats.totalLabel}</span>
              <BarChart3 className="h-4 w-4 text-emerald-500" />
            </div>
            <div className="mt-2 text-2xl font-semibold tabular-nums text-slate-900 dark:text-zinc-100">
              {formatNumberTr(stats.totalOrAvg, activeMetric)}
            </div>
            <div className="mt-0.5 text-[11px] text-slate-500 dark:text-zinc-400">
              {chartData.length.toLocaleString("tr-TR")} dönem verisi
            </div>
          </div>

          <div className="rounded-2xl border border-slate-200/80 bg-white p-4 dark:border-zinc-800 dark:bg-[#1e1f20]">
            <div className="flex items-center justify-between text-xs text-slate-500 dark:text-zinc-400">
              <span>Dönem Ortalaması</span>
              <BarChart3 className="h-4 w-4 text-purple-500" />
            </div>
            <div className="mt-2 text-2xl font-semibold tabular-nums text-slate-900 dark:text-zinc-100">
              {stats.avg.toLocaleString("tr-TR", { maximumFractionDigits: 1 })}
            </div>
            <div className="mt-0.5 text-[11px] text-slate-500 dark:text-zinc-400">
              {metricLabel} ortalaması
            </div>
          </div>

          <div className="rounded-2xl border border-slate-200/80 bg-white p-4 dark:border-zinc-800 dark:bg-[#1e1f20]">
            <div className="flex items-center justify-between text-xs text-slate-500 dark:text-zinc-400">
              <span>En Yüksek</span>
              <TrendingUp className="h-4 w-4 text-blue-500" />
            </div>
            <div className="mt-2 text-2xl font-semibold tabular-nums text-slate-900 dark:text-zinc-100">
              {formatNumberTr(stats.maxVal, activeMetric)}
            </div>
            <div className="mt-0.5 text-[11px] text-slate-500 dark:text-zinc-400">
              Dönem: {stats.maxPeriod}
            </div>
          </div>

          <div className="rounded-2xl border border-slate-200/80 bg-white p-4 dark:border-zinc-800 dark:bg-[#1e1f20]">
            <div className="flex items-center justify-between text-xs text-slate-500 dark:text-zinc-400">
              <span>En Düşük</span>
              <TrendingDown className="h-4 w-4 text-amber-500" />
            </div>
            <div className="mt-2 text-2xl font-semibold tabular-nums text-slate-900 dark:text-zinc-100">
              {formatNumberTr(stats.minVal, activeMetric)}
            </div>
            <div className="mt-0.5 text-[11px] text-slate-500 dark:text-zinc-400">
              Dönem: {stats.minPeriod}
            </div>
          </div>
        </div>
      )}

      {/* Birden fazla sayısal metrik varsa metrik seçici */}
      {metricKeys.length > 1 && (
        <div className="flex flex-wrap items-center gap-2">
          {metricKeys.map((key) => {
            const active = key === activeMetric;
            return (
              <button
                key={key}
                type="button"
                onClick={() => setSelectedMetric(key)}
                className={`rounded-full px-3.5 py-1.5 text-xs font-medium transition ${
                  active
                    ? "bg-blue-600 text-white"
                    : "border border-slate-200 bg-white text-slate-600 hover:bg-slate-100 dark:border-zinc-700 dark:bg-[#1e1f20] dark:text-zinc-300 dark:hover:bg-zinc-800"
                }`}
              >
                {translateKey(key)}
              </button>
            );
          })}
        </div>
      )}

      {/* Sabit Şablon Trend Grafiği */}
      <TrendComposedChart
        data={chartData}
        xKey={xKey}
        yKey={activeMetric}
        title={title}
        subtitle={subtitle}
        periodLabel={periodLabel}
        barLabel={metricLabel}
        lineLabel="Trend"
        avgLabel="Ortalama"
      />

      {/* Aranabilir ve Sıralanabilir Türkçe Veri Tablosu */}
      <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-zinc-800 dark:bg-[#1e1f20]">
        <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2">
            <Table2 className="h-4 w-4 text-purple-500" />
            <h4 className="text-sm font-semibold text-slate-900 dark:text-zinc-100">
              Detaylı Veri Tablosu ({filteredRows.length.toLocaleString("tr-TR")} kayıt)
            </h4>
          </div>
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-slate-400" />
            <input
              type="text"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="Tabloda ara..."
              className="w-full rounded-xl border border-slate-200 bg-slate-50 py-1.5 pl-8 pr-3 text-xs text-slate-900 outline-none focus:border-blue-500 dark:border-zinc-700 dark:bg-[#131314] dark:text-zinc-100"
            />
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full border-collapse text-left text-xs">
            <thead>
              <tr className="border-b border-slate-200 dark:border-zinc-800">
                {columns.map((col) => (
                  <th
                    key={col}
                    className="whitespace-nowrap px-3 py-2.5 font-semibold text-slate-600 dark:text-zinc-300"
                  >
                    <button
                      type="button"
                      onClick={() => {
                        if (sortCol === col) {
                          setSortAsc(!sortAsc);
                        } else {
                          setSortCol(col);
                          setSortAsc(false);
                        }
                      }}
                      className="inline-flex items-center gap-1 hover:text-blue-500"
                    >
                      <span>{translateKey(col)}</span>
                      <ArrowUpDown className="h-3 w-3 opacity-60" />
                    </button>
                  </th>
                ))}
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-zinc-800/70">
              {(() => {
                const seenKeys = new Map<string, number>();
                return filteredRows.slice(0, 150).map((row) => {
                  const baseKey =
                    columns.map((col) => `${col}:${toSafeString(row[col])}`).join("|") || "row";
                  const count = (seenKeys.get(baseKey) ?? 0) + 1;
                  seenKeys.set(baseKey, count);
                  const rowKey = count === 1 ? baseKey : `${baseKey}#${count}`;
                  return (
                    <tr
                      key={rowKey}
                      className="transition-colors hover:bg-slate-50/80 dark:hover:bg-zinc-800/40"
                    >
                      {columns.map((col) => (
                        <td
                          key={col}
                          className="whitespace-nowrap px-3 py-2 tabular-nums text-slate-700 dark:text-zinc-300"
                        >
                          {formatCell(row[col], col)}
                        </td>
                      ))}
                    </tr>
                  );
                });
              })()}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
