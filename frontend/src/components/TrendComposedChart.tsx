"use client";

import React, { useMemo } from "react";
import {
  ResponsiveContainer,
  ComposedChart,
  Bar,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ReferenceLine,
} from "recharts";

export interface TrendComposedChartProps {
  data: unknown;
  xKey: string;
  yKey: string;
  title?: string;
  subtitle?: string;
  periodLabel?: string;
  barLabel?: string;
  lineLabel?: string;
  avgLabel?: string;
  height?: number;
}

function formatCompactAxis(value: number): string {
  const abs = Math.abs(value);
  if (abs >= 1_000_000) {
    return `${(value / 1_000_000).toLocaleString("tr-TR", {
      minimumFractionDigits: 0,
      maximumFractionDigits: 1,
    })}M`;
  }
  if (abs >= 1_000) {
    return `${(value / 1_000).toLocaleString("tr-TR", {
      minimumFractionDigits: 0,
      maximumFractionDigits: 1,
    })}K`;
  }
  return value.toLocaleString("tr-TR", { maximumFractionDigits: 1 });
}

export default function TrendComposedChart({
  data,
  xKey,
  yKey,
  title = "Yıllara Göre Trend",
  subtitle,
  periodLabel = "Toplam yıl",
  barLabel = "Değer",
  lineLabel = "Trend",
  avgLabel = "Ortalama",
  height = 320,
}: TrendComposedChartProps) {
  const { chartRows, average } = useMemo(() => {
    let rawList: unknown[] = [];
    if (Array.isArray(data)) {
      rawList = data;
    } else if (data && typeof data === "object") {
      rawList = [data];
    }

    const normalized = rawList
      .filter((item): item is Record<string, unknown> => Boolean(item && typeof item === "object"))
      .map((item) => {
        const rawY = item[yKey];
        const numericY =
          typeof rawY === "number"
            ? rawY
            : Number(String(rawY ?? 0).replace(",", "."));
        return {
          ...item,
          __x: item[xKey] ?? "",
          __y: Number.isFinite(numericY) ? numericY : 0,
        };
      });

    const total = normalized.reduce((acc, row) => acc + row.__y, 0);
    const avg = normalized.length > 0 ? total / normalized.length : 0;

    return { chartRows: normalized, average: avg };
  }, [data, xKey, yKey]);

  if (chartRows.length === 0) {
    return (
      <div className="rounded-2xl border border-slate-200/80 bg-white p-6 text-center text-sm text-slate-500 dark:border-zinc-800 dark:bg-[#1e1f20] dark:text-zinc-400">
        Görüntülenecek zaman serisi verisi bulunamadı.
      </div>
    );
  }

  return (
    <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-zinc-800 dark:bg-[#1e1f20]">
      <div className="mb-4 flex flex-wrap items-start justify-between gap-2">
        <div>
          <h3 className="text-base font-semibold text-slate-900 dark:text-zinc-100">
            {title}
          </h3>
          {subtitle && (
            <p className="mt-0.5 text-xs text-slate-500 dark:text-zinc-400">
              {subtitle}
            </p>
          )}
        </div>
        <span className="text-xs font-medium tabular-nums text-slate-500 dark:text-zinc-400">
          {periodLabel}: {chartRows.length.toLocaleString("tr-TR")}
        </span>
      </div>

      <div style={{ width: "100%", height }}>
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart
            data={chartRows}
            margin={{ top: 10, right: 12, left: 4, bottom: 4 }}
          >
            <CartesianGrid
              strokeDasharray="3 3"
              stroke="#71717a"
              strokeOpacity={0.35}
            />
            <XAxis
              dataKey="__x"
              tick={{ fill: "#94a3b8", fontSize: 12 }}
              minTickGap={18}
              tickLine={{ stroke: "#52525b" }}
              axisLine={{ stroke: "#52525b" }}
            />
            <YAxis
              tick={{ fill: "#94a3b8", fontSize: 12 }}
              width={56}
              tickFormatter={(v) =>
                typeof v === "number" ? formatCompactAxis(v) : String(v ?? "")
              }
              tickLine={{ stroke: "#52525b" }}
              axisLine={{ stroke: "#52525b" }}
            />
            <Tooltip
              formatter={(value, name) => {
                if (name === "__line_hidden__") return [null, null];
                const formatted =
                  typeof value === "number"
                    ? value.toLocaleString("tr-TR", { maximumFractionDigits: 2 })
                    : String(value ?? "");
                return [formatted, barLabel];
              }}
              labelFormatter={(label) => String(label ?? "")}
              contentStyle={{
                backgroundColor: "#18181b",
                border: "1px solid #3f3f46",
                borderRadius: "12px",
                color: "#f4f4f5",
              }}
              itemStyle={{ color: "#e4e4e7" }}
            />
            <ReferenceLine
              y={average}
              stroke="#a855f7"
              strokeDasharray="4 4"
              strokeWidth={1.5}
              strokeOpacity={0.85}
            />
            <Bar
              dataKey="__y"
              name={barLabel}
              fill="#10b981"
              radius={[2, 2, 0, 0]}
              maxBarSize={26}
            />
            <Line
              type="monotone"
              dataKey="__y"
              name="__line_hidden__"
              stroke="#a855f7"
              strokeWidth={2.2}
              dot={false}
              activeDot={{ r: 4, fill: "#a855f7", stroke: "#ffffff", strokeWidth: 1.5 }}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>

      {/* Temiz Türkçe Lejant */}
      <div className="mt-3 flex flex-wrap items-center justify-center gap-5 text-xs text-slate-600 dark:text-zinc-300">
        <div className="inline-flex items-center gap-1.5">
          <span className="h-2.5 w-2.5 rounded-xs bg-[#10b981]" />
          <span>{barLabel}</span>
        </div>
        <div className="inline-flex items-center gap-1.5">
          <span className="h-0.5 w-4 rounded-full bg-[#a855f7]" />
          <span>{lineLabel}</span>
        </div>
        <div className="inline-flex items-center gap-1.5 tabular-nums">
          <span className="w-4 border-t-2 border-dashed border-[#a855f7]" />
          <span>
            {avgLabel}:{" "}
            {average.toLocaleString("tr-TR", { maximumFractionDigits: 1 })}
          </span>
        </div>
      </div>
    </div>
  );
}
