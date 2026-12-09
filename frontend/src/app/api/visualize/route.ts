import { NextRequest, NextResponse } from "next/server";
import { transform } from "sucrase";
import { detectTimeSeriesSchema, extractJsonSample } from "@/lib/jsonSampler";
import { resolveEntityLabel } from "@/types/chat";
import type { VisualizeRequestPayload, VisualizeResponsePayload } from "@/types/chat";

const SYSTEM_INSTRUCTIONS = `Sen Next.js + React + Recharts dashboard üreten bir uzmansın. Verilen 1-2 JSON örneğine göre %100 Türkçe, özlü (120-190 satır) raw Next.js bileşeni üret.

Kurallar:
- Sadece ham TSX/JSX döndür (markdown \`\`\` veya açıklama yazma). İlk 2 satır:
  // @title: Kısa Türkçe Başlık
  // @summary: 1 cümle Türkçe özet
  Ardından 'use client';, importlar ve \`export default function GeneratedDashboard({ data })\`.
- Örnek veriyi gömme; \`const rows = Array.isArray(data) ? data : (data && typeof data === 'object' ? [data] : []);\` ile tüm \`data\` prop'unu dinamik işle.
- Tüm hook'ları (\`useState\`, \`useMemo\`) en üstte çağır; \`if (!rows.length)\` dönüşünü hook'lardan sonra yaz. Alan adlarını birebir oku, \`Number(r.x ?? 0)\` ile güvenli hesapla.
- Tüm başlık, KPI, grafik, tooltip, lejant ve tablo sütunlarını doğal Türkçeye çevir. Sayıları \`toLocaleString('tr-TR')\`, Y eksenini kısa (\`1,5M\`, \`450K\`), yüzdeleri \`%12,4\` biçiminde göster.
- Yapı: üstte 3-4 KPI kartı (\`.map()\` ile), veriye uygun 1-2 Recharts grafiği (\`height: 320\` + \`ResponsiveContainer\`, \`YAxis width={60}\`, tekil kayıtta yüzde ile kişi sayısını aynı eksene koyma), altta aranabilir/sıralanabilir Türkçe tablo.
- Sadece \`react\`, \`recharts\`, \`lucide-react\` import et (\`PieChart\` çakışmasında alias kullan). \`fetch\`/\`window\`/\`localStorage\`/\`next/image\` kullanma.
- Stil: açık/koyu uyumlu Tailwind (\`bg-white dark:bg-[#1e1f20] border border-slate-200/80 dark:border-zinc-800 rounded-2xl p-5\`), palet \`['#4285f4','#a855f7','#10b981','#f59e0b','#ec4899','#06b6d4']\`, koyu tooltip (\`#18181b\`) ve \`#94a3b8\` eksen yazısı.`;

function extractTextFromOutputArray(output: unknown[]): string {
  const parts: string[] = [];
  for (const item of output) {
    if (!item || typeof item !== "object") continue;
    const content = (item as Record<string, unknown>).content;
    if (!Array.isArray(content)) continue;
    for (const block of content) {
      if (!block || typeof block !== "object") continue;
      const text = (block as Record<string, unknown>).text;
      if (typeof text === "string" && text.trim()) {
        parts.push(text);
      }
    }
  }
  return parts.join("\n");
}

function extractTextFromResponsesApi(raw: unknown): {
  text: string;
  incomplete: boolean;
} {
  if (!raw || typeof raw !== "object") {
    return { text: "", incomplete: false };
  }
  const obj = raw as Record<string, unknown>;
  const incomplete = obj.status === "incomplete";

  if (typeof obj.output_text === "string" && obj.output_text.trim()) {
    return { text: obj.output_text, incomplete };
  }

  if (Array.isArray(obj.output)) {
    const joined = extractTextFromOutputArray(obj.output);
    if (joined) {
      return { text: joined, incomplete };
    }
  }

  if (Array.isArray(obj.choices) && obj.choices.length > 0) {
    const first = obj.choices[0] as Record<string, unknown>;
    const msg = first.message as Record<string, unknown> | undefined;
    if (typeof msg?.content === "string") {
      return {
        text: msg.content,
        incomplete: first.finish_reason === "length",
      };
    }
  }

  return { text: "", incomplete };
}

function stripMarkdownCodeFence(text: string): string {
  const startFence = text.indexOf("```");
  if (startFence === -1) {
    return text;
  }
  const firstNewline = text.indexOf("\n", startFence);
  if (firstNewline === -1) {
    return text;
  }
  const endFence = text.indexOf("```", firstNewline + 1);
  if (endFence === -1) {
    return text.slice(firstNewline + 1).trim();
  }
  return text.slice(firstNewline + 1, endFence).trim();
}

function extractCommentDirective(lines: string[], tag: string): string | null {
  for (const line of lines) {
    const trimmed = line.trim();
    if (!trimmed.startsWith("//")) continue;
    const afterComment = trimmed.slice(2).trim();
    if (afterComment.startsWith(tag)) {
      return afterComment.slice(tag.length).trim();
    }
  }
  return null;
}

function isCodeStartLine(trimmed: string): boolean {
  if (trimmed.startsWith("//") && trimmed.slice(2).trimStart().startsWith("@title:")) {
    return true;
  }
  return (
    trimmed.startsWith("'use client'") ||
    trimmed.startsWith('"use client"') ||
    trimmed.startsWith("import ") ||
    trimmed.startsWith("export default ")
  );
}

function cleanGeneratedCode(rawText: string): {
  code: string;
  title: string;
  summary: string;
} {
  let cleaned = stripMarkdownCodeFence(rawText.trim());
  const lines = cleaned.split(/\r?\n/);

  const title = extractCommentDirective(lines, "@title:") ?? "Veri Görünümü";
  const summary = extractCommentDirective(lines, "@summary:") ?? "";

  const startLineIndex = lines.findIndex((line) => isCodeStartLine(line.trim()));
  if (startLineIndex > 0) {
    cleaned = lines.slice(startLineIndex).join("\n").trim();
  }

  return { code: cleaned, title, summary };
}

function isClientOrCssLine(trimmed: string): boolean {
  if (
    trimmed === "'use client'" ||
    trimmed === "'use client';" ||
    trimmed === '"use client"' ||
    trimmed === '"use client";'
  ) {
    return true;
  }
  if (!trimmed.startsWith("import ")) {
    return false;
  }
  return (
    trimmed.endsWith(".css';") ||
    trimmed.endsWith(".css'") ||
    trimmed.endsWith('.css";') ||
    trimmed.endsWith('.css"')
  );
}

function validateGeneratedSyntax(rawCode: string): string | null {
  try {
    const prepared = rawCode
      .split(/\r?\n/)
      .filter((line) => !isClientOrCssLine(line.trim()))
      .join("\n");
    transform(prepared, {
      transforms: ["typescript", "jsx", "imports"],
      jsxRuntime: "classic",
      production: true,
    });
    return null;
  } catch (err) {
    return err instanceof Error ? err.message : "Sözdizimi hatası";
  }
}

async function callOpenAiResponses({
  apiKey,
  baseUrl,
  model,
  reasoningEffort,
  maxOutputTokens,
  userInput,
}: {
  apiKey: string;
  baseUrl: string;
  model: string;
  reasoningEffort: string;
  maxOutputTokens: number;
  userInput: string;
}): Promise<{
  ok: boolean;
  text: string;
  incomplete: boolean;
  errorMessage?: string;
}> {
  const isResponsesEndpoint = baseUrl.includes("/responses");

  const serviceTier = process.env.AI_SERVICE_TIER || "fast";

  const payload: Record<string, unknown> = isResponsesEndpoint
    ? {
        model,
        instructions: SYSTEM_INSTRUCTIONS,
        input: userInput,
        max_output_tokens: maxOutputTokens,
        service_tier: serviceTier,
      }
    : {
        model,
        messages: [
          { role: "system", content: SYSTEM_INSTRUCTIONS },
          { role: "user", content: userInput },
        ],
        max_tokens: maxOutputTokens,
        service_tier: serviceTier,
      };

  if (isResponsesEndpoint && reasoningEffort && /^(gpt-5|o1|o3|o4)/i.test(model)) {
    payload.reasoning = { effort: reasoningEffort };
  }

  const response = await fetch(baseUrl, {
    method: "POST",
    headers: {
      Authorization: `Bearer ${apiKey}`,
      "Content-Type": "application/json",
    },
    body: JSON.stringify(payload),
    cache: "no-store",
    signal: AbortSignal.timeout(90000),
  });

  const rawBody = await response.text();
  if (!response.ok) {
    let errorMessage = `AI yanıt hatası (HTTP ${response.status})`;
    try {
      const errJson = JSON.parse(rawBody) as { error?: { message?: string } };
      if (errJson?.error?.message) {
        errorMessage = errJson.error.message;
      }
    } catch {
      if (rawBody.trim()) {
        errorMessage = `${errorMessage}: ${rawBody.slice(0, 300)}`;
      }
    }
    return { ok: false, text: "", incomplete: false, errorMessage };
  }

  const parsed = JSON.parse(rawBody) as unknown;
  const extracted = extractTextFromResponsesApi(parsed);
  return {
    ok: true,
    text: extracted.text,
    incomplete: extracted.incomplete,
  };
}

function buildInstantTimeSeriesPayload(
  timeSeriesSchema: NonNullable<ReturnType<typeof detectTimeSeriesSchema>>,
  entityLabel: string | null,
  prompt: string
): VisualizeResponsePayload {
  const title = entityLabel || "Yıllara Göre Trend";
  const subtitle = prompt.trim().slice(0, 140) || "Zaman serisi dağılımı ve dönem özeti";

  const instantCode = `'use client';
import React from 'react';
import TimeSeriesDashboard from '@/components/TimeSeriesDashboard';

export default function GeneratedDashboard({ data }) {
  return (
    <TimeSeriesDashboard
      data={data}
      xKey={${JSON.stringify(timeSeriesSchema.xKey)}}
      yKey={${JSON.stringify(timeSeriesSchema.yKey)}}
      title={${JSON.stringify(title)}}
      subtitle={${JSON.stringify(subtitle)}}
      periodLabel={${JSON.stringify(timeSeriesSchema.periodLabel)}}
    />
  );
}`;

  return {
    success: true,
    code: instantCode,
    title,
    summary: subtitle,
  };
}

function resolveRetryFixNote(incomplete: boolean, syntaxError: string | null): string | undefined {
  if (incomplete) {
    return "DİKKAT: Önceki çıktı token sınırında yarım kesildi! Kodu daha özlü (120-180 satır) yaz ve tüm etiketleri eksiksiz kapat.";
  }
  if (syntaxError) {
    return `DİKKAT: Önceki üretimde sözdizimi hatası oluştu (${syntaxError}). Geçerli, eksiksiz TSX/JSX üret.`;
  }
  return undefined;
}

function buildVisualizationInput(
  body: VisualizeRequestPayload,
  entityLabel: string | null,
  shape: string,
  totalCount: number,
  sampleCount: number,
  sampleJsonText: string,
  extraFixNote?: string
): string {
  const shapeLabel =
    shape === "single-object"
      ? "Tekil JSON nesnesi"
      : `JSON listesi (toplam ${totalCount} kayıt)`;
  const sampleHeader =
    shape === "single-object"
      ? "Örnek JSON (tekil):"
      : `Örnek JSON (ilk ${sampleCount}):`;

  return [
    `Soru: ${body.prompt || "Bu JSON verisini görselleştir."}`,
    entityLabel ? `Kaynak: ${entityLabel}` : null,
    `Veri Şekli: ${shapeLabel}`,
    extraFixNote || null,
    `${sampleHeader}\n${sampleJsonText}`,
  ]
    .filter(Boolean)
    .join("\n\n");
}

interface VisualizeAiConfig {
  apiKey: string;
  baseUrl: string;
  primaryModel: string;
  fallbackModel: string;
  reasoningEffort: string;
  maxOutputTokens: number;
}

function readVisualizeAiConfig(): VisualizeAiConfig | null {
  const apiKey = process.env.AI_API_KEY;
  if (!apiKey) {
    return null;
  }
  return {
    apiKey,
    baseUrl: process.env.AI_BASE_URL || "https://api.openai.com/v1/responses",
    primaryModel: process.env.AI_MODEL || "gpt-5-mini",
    fallbackModel: process.env.AI_FALLBACK_MODEL || "gpt-4.1-mini",
    reasoningEffort: process.env.AI_REASONING_EFFORT || "minimal",
    maxOutputTokens: Math.max(Number(process.env.AI_MAX_OUTPUT_TOKENS || "8192"), 4096),
  };
}

async function generateDashboardWithRetry(
  config: VisualizeAiConfig,
  buildUserInput: (fixNote?: string) => string
): Promise<VisualizeResponsePayload> {
  let aiResult = await callOpenAiResponses({
    apiKey: config.apiKey,
    baseUrl: config.baseUrl,
    model: config.primaryModel,
    reasoningEffort: config.reasoningEffort,
    maxOutputTokens: config.maxOutputTokens,
    userInput: buildUserInput(),
  });

  let cleaned = aiResult.ok && aiResult.text.trim() ? cleanGeneratedCode(aiResult.text) : null;
  let syntaxError = cleaned ? validateGeneratedSyntax(cleaned.code) : "Boş çıktı";

  if (!aiResult.ok || aiResult.incomplete || !cleaned || syntaxError) {
    const useFallback =
      Boolean(config.fallbackModel) && config.fallbackModel !== config.primaryModel;
    const retryModel = useFallback ? config.fallbackModel : config.primaryModel;
    const retryEffort = retryModel === config.primaryModel ? config.reasoningEffort : "";
    const fixNote = resolveRetryFixNote(aiResult.incomplete, syntaxError);

    aiResult = await callOpenAiResponses({
      apiKey: config.apiKey,
      baseUrl: config.baseUrl,
      model: retryModel,
      reasoningEffort: retryEffort,
      maxOutputTokens: Math.max(config.maxOutputTokens, 8192),
      userInput: buildUserInput(fixNote),
    });

    if (aiResult.ok && aiResult.text.trim()) {
      cleaned = cleanGeneratedCode(aiResult.text);
      syntaxError = validateGeneratedSyntax(cleaned.code);
    }
  }

  if (!aiResult.ok || !cleaned || syntaxError) {
    return {
      success: false,
      code: "",
      summary: "",
      title: "",
      error: aiResult.errorMessage || "Dashboard oluşturulamadı.",
    };
  }

  return {
    success: true,
    code: cleaned.code,
    title: cleaned.title,
    summary: cleaned.summary,
  };
}

export async function POST(request: NextRequest) {
  try {
    const config = readVisualizeAiConfig();
    if (!config) {
      return NextResponse.json<VisualizeResponsePayload>(
        {
          success: false,
          code: "",
          summary: "",
          title: "",
          error: "AI yapılandırması eksik.",
        },
        { status: 500 }
      );
    }

    const body = (await request.json().catch(() => null)) as VisualizeRequestPayload | null;
    if (!body || body.sampleData === undefined) {
      return NextResponse.json<VisualizeResponsePayload>(
        {
          success: false,
          code: "",
          summary: "",
          title: "",
          error: "Görselleştirme için veri gerekli.",
        },
        { status: 400 }
      );
    }

    // Sunucu tarafında da yalnızca ilk 2 örneği garanti altına al
    const enforcedSample = extractJsonSample(body.sampleData);
    const totalCount =
      typeof body.totalCount === "number" && body.totalCount > 0
        ? body.totalCount
        : enforcedSample.totalCount;
    const shape = body.shape || enforcedSample.shape;
    const entityLabel = resolveEntityLabel(body.entityType);
    const timeSeriesSchema = detectTimeSeriesSchema(enforcedSample.sampleData, totalCount);

    // Zaman serisi tespit edilirse OpenAI'a hiç istek atmadan (0 token, anında) hazır şablonu döndür
    if (timeSeriesSchema) {
      return NextResponse.json<VisualizeResponsePayload>(
        buildInstantTimeSeriesPayload(timeSeriesSchema, entityLabel, body.prompt || ""),
        { status: 200 }
      );
    }

    const sampleJsonText = JSON.stringify(enforcedSample.sampleData, null, 2);
    const result = await generateDashboardWithRetry(config, (fixNote) =>
      buildVisualizationInput(
        body,
        entityLabel,
        shape,
        totalCount,
        enforcedSample.sampleCount,
        sampleJsonText,
        fixNote
      )
    );

    return NextResponse.json<VisualizeResponsePayload>(result, {
      status: result.success ? 200 : 502,
    });
  } catch (error) {
    const message =
      error instanceof Error
        ? error.message
        : "Görselleştirme oluşturulurken bir hata oluştu.";
    return NextResponse.json<VisualizeResponsePayload>(
      {
        success: false,
        code: "",
        summary: "",
        title: "",
        error: message,
      },
      { status: 500 }
    );
  }
}
