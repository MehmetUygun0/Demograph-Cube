"use client";

import React from "react";
import * as Recharts from "recharts";
import * as LucideIcons from "lucide-react";
import { transform } from "sucrase";
import TrendComposedChart from "@/components/TrendComposedChart";
import TimeSeriesDashboard from "@/components/TimeSeriesDashboard";

export type CompiledDashboardComponent = React.ComponentType<{
  data: unknown;
}>;

export interface CompileDashboardResult {
  Component: CompiledDashboardComponent | null;
  error: string | null;
}

const lucideProxy = new Proxy(
  { ...LucideIcons, default: LucideIcons, __esModule: true } as Record<string, unknown>,
  {
    get(target, prop: string | symbol) {
      if (typeof prop === "symbol") {
        return Reflect.get(target, prop);
      }
      if (prop in target) {
        return target[prop];
      }
      if (prop === "then" || prop === "__esModule" || prop === "default") {
        return target[prop];
      }
      // AI var olmayan bir Lucide ikon adı üretirse bileşenin çökmesini önle
      return LucideIcons.BarChart3;
    },
  }
);

const rechartsModule = {
  ...Recharts,
  default: Recharts,
  __esModule: true,
};

const reactModule = {
  ...React,
  default: React,
  __esModule: true,
};

// AI'ın JSX içinde kullanıp import satırına eklemeyi unuttuğu React / Recharts / Lucide sembolleri ve hazır şablonlar için yedek kapsam
const AMBIENT_SCOPE: Record<string, unknown> = {
  ...LucideIcons,
  PieChartIcon: LucideIcons.PieChart,
  BarChartIcon: LucideIcons.BarChart3,
  ...Recharts,
  TrendComposedChart,
  TimeSeriesDashboard,
  useState: React.useState,
  useMemo: React.useMemo,
  useEffect: React.useEffect,
  useCallback: React.useCallback,
  useRef: React.useRef,
  Fragment: React.Fragment,
};

const trendChartModule = {
  default: TrendComposedChart,
  TrendComposedChart,
  __esModule: true,
};

const timeSeriesDashboardModule = {
  default: TimeSeriesDashboard,
  TimeSeriesDashboard,
  __esModule: true,
};

function sandboxRequire(moduleName: string): unknown {
  const normalized = moduleName.trim().toLowerCase();
  if (normalized === "react") {
    return reactModule;
  }
  if (normalized === "recharts") {
    return rechartsModule;
  }
  if (normalized === "lucide-react") {
    return lucideProxy;
  }
  if (
    normalized === "@/components/trendcomposedchart" ||
    normalized === "./trendcomposedchart" ||
    normalized === "trendcomposedchart"
  ) {
    return trendChartModule;
  }
  if (
    normalized === "@/components/timeseriesdashboard" ||
    normalized === "./timeseriesdashboard" ||
    normalized === "timeseriesdashboard"
  ) {
    return timeSeriesDashboardModule;
  }
  throw new Error(
    `Desteklenmeyen modül import edildi: "${moduleName}". Yalnızca 'react', 'recharts' ve 'lucide-react' kullanılabilir.`
  );
}

function unwrapMarkdownFence(code: string): string {
  const startFence = code.indexOf("```");
  if (startFence === -1) {
    return code;
  }
  const firstNewline = code.indexOf("\n", startFence);
  if (firstNewline === -1) {
    return code;
  }
  const endFence = code.indexOf("```", firstNewline + 1);
  if (endFence === -1) {
    return code.slice(firstNewline + 1).trim();
  }
  return code.slice(firstNewline + 1, endFence).trim();
}

function isClientDirectiveLine(trimmedLine: string): boolean {
  return (
    trimmedLine === "'use client'" ||
    trimmedLine === "'use client';" ||
    trimmedLine === '"use client"' ||
    trimmedLine === '"use client";'
  );
}

function isCssImportLine(trimmedLine: string): boolean {
  if (!trimmedLine.startsWith("import ")) {
    return false;
  }
  return (
    trimmedLine.endsWith(".css';") ||
    trimmedLine.endsWith(".css'") ||
    trimmedLine.endsWith('.css";') ||
    trimmedLine.endsWith('.css"')
  );
}

function preprocessCode(rawCode: string): string {
  let code = unwrapMarkdownFence(rawCode.trim());

  code = code
    .split(/\r?\n/)
    .filter((line) => {
      const trimmed = line.trim();
      return !isClientDirectiveLine(trimmed) && !isCssImportLine(trimmed);
    })
    .join("\n")
    .trim();

  // export default yoksa ilk React bileşen fonksiyonunu otomatik export default yap
  const hasExport =
    /\bexport\s+default\b/.test(code) ||
    /\bmodule\.exports\b/.test(code) ||
    /\bexport\s+(?:function|const)\s+[A-Z]/.test(code);

  if (!hasExport) {
    const fnMatch =
      code.match(/function\s+([A-Z][A-Za-z0-9_]*)\s*\(/) ||
      code.match(/const\s+([A-Z][A-Za-z0-9_]*)\s*=\s*(?:\(|function)/);
    if (fnMatch?.[1]) {
      code = `${code}\nexport default ${fnMatch[1]};`;
    }
  }

  return code;
}

/**
 * Derlenmiş kodda kullanılıp import edilmemiş React/Recharts/Lucide sembollerini
 * yerel değişkenlerle çakışmayacak şekilde otomatik bağlar.
 */
function buildAmbientPreamble(transpiled: string): string {
  // Kodda tanımlanmış yerel değişken/fonksiyon/sınıf adlarını topla
  const declared = new Set<string>();
  const declRegex = /\b(?:const|let|var|function|class)\s+([A-Za-z_$][A-Za-z0-9_$]*)/g;
  let match: RegExpExecArray | null;
  while ((match = declRegex.exec(transpiled)) !== null) {
    declared.add(match[1]);
  }

  // Özellik erişimi (.Prop) olmayan bağımsız tanımlayıcıları bul
  const needed = new Set<string>();
  const identRegex = /(?<![.\w$])([A-Za-z_$][A-Za-z0-9_$]*)\b(?!\s*:)/g;
  while ((match = identRegex.exec(transpiled)) !== null) {
    const name = match[1];
    if (
      !declared.has(name) &&
      Object.prototype.hasOwnProperty.call(AMBIENT_SCOPE, name) &&
      name !== "default" &&
      name !== "__esModule"
    ) {
      needed.add(name);
    }
  }

  if (needed.size === 0) {
    return "";
  }

  return Array.from(needed)
    .map((name) => `var ${name} = __dcScope[${JSON.stringify(name)}];`)
    .join("\n");
}

/**
 * AI'dan dönen ham Next.js / React TSX-JSX kodunu tarayıcıda Sucrase ile
 * derleyip kontrollü kapsamda çalıştırılabilir React bileşenine dönüştürür.
 */
export function compileDynamicDashboard(rawCode: string): CompileDashboardResult {
  if (!rawCode || !rawCode.trim()) {
    return { Component: null, error: "Derlenecek Next.js kodu boş." };
  }

  try {
    const prepared = preprocessCode(rawCode);

    // Strict mode'da "eval" parametre adı SyntaxError fırlatır; yasaklı dinamik çağrıları statik engelle
    if (/\beval\s*\(/.test(prepared) || /\bnew\s+Function\s*\(/.test(prepared)) {
      return {
        Component: null,
        error: "Güvenlik nedeniyle dinamik eval/Function çağrısına izin verilmez.",
      };
    }

    const { code: transpiled } = transform(prepared, {
      transforms: ["typescript", "jsx", "imports"],
      jsxRuntime: "classic",
      production: true,
    });

    const preamble = buildAmbientPreamble(transpiled);
    const executableBody = preamble ? `${preamble}\n${transpiled}` : transpiled;

    const moduleObj: { exports: Record<string, unknown> } = { exports: {} };

    // Yan etkisiz çalışma için tarayıcı ağ/depolama globallerini gölgele
    const evaluator = new Function(
      "require",
      "exports",
      "module",
      "React",
      "__dcScope",
      "fetch",
      "XMLHttpRequest",
      "localStorage",
      "sessionStorage",
      "WebSocket",
      executableBody
    );

    evaluator(
      sandboxRequire,
      moduleObj.exports,
      moduleObj,
      React,
      AMBIENT_SCOPE,
      undefined,
      undefined,
      undefined,
      undefined,
      undefined
    );

    const exported = moduleObj.exports;
    let candidate: unknown = exported?.default;

    if (typeof candidate !== "function") {
      candidate = Object.values(exported).find((val) => typeof val === "function");
    }

    if (typeof candidate !== "function") {
      return {
        Component: null,
        error: "Üretilen Next.js kodunda geçerli bir `export default` React bileşeni bulunamadı.",
      };
    }

    return {
      Component: candidate as CompiledDashboardComponent,
      error: null,
    };
  } catch (err) {
    const message =
      err instanceof Error ? err.message : "Bileşen derlenirken bilinmeyen bir hata oluştu.";
    return {
      Component: null,
      error: message,
    };
  }
}
