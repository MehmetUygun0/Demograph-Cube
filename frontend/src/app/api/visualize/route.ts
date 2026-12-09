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
    const parts: string[] = [];
    for (const item of obj.output) {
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
    if (parts.length > 0) {
      return { text: parts.join("\n"), incomplete };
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

function cleanGeneratedCode(rawText: string): {
  code: string;
  title: string;
  summary: string;
} {
  let cleaned = rawText.trim();

  const fenceMatch = cleaned.match(/```(?:tsx|jsx|typescript|javascript|ts|js)?\s*([\s\S]*?)```/i);
  if (fenceMatch?.[1]) {
    cleaned = fenceMatch[1].trim();
  } else {
    cleaned = cleaned
      .replace(/^```(?:tsx|jsx|typescript|javascript|ts|js)?\s*/i, "")
      .replace(/\s*```$/i, "")
      .trim();
  }

  let title = "Veri Görünümü";
  let summary = "";

  const titleMatch = cleaned.match(/^\/\/\s*@title:\s*(.+)$/m);
  if (titleMatch?.[1]) {
    title = titleMatch[1].trim();
  }

  const summaryMatch = cleaned.match(/^\/\/\s*@summary:\s*(.+)$/m);
  if (summaryMatch?.[1]) {
    summary = summaryMatch[1].trim();
  }

  const codeStartIndex = cleaned.search(
    /(^\/\/\s*@title:|^\s*['"]use client['"]|^\s*import\s+|^\s*export\s+default\s+)/m
  );
  if (codeStartIndex > 0) {
    cleaned = cleaned.slice(codeStartIndex).trim();
  }

  return { code: cleaned, title, summary };
}

function validateGeneratedSyntax(rawCode: string): string | null {
  try {
    const prepared = rawCode
      .replace(/^\s*['"]use client['"];?\s*/gm, "")
      .replace(/^\s*import\s+['"][^'"]+\.css['"];?\s*$/gm, "");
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

export async function POST(request: NextRequest) {
  try {
    const apiKey = process.env.AI_API_KEY;
    const baseUrl = process.env.AI_BASE_URL || "https://api.openai.com/v1/responses";
    const primaryModel = process.env.AI_MODEL || "gpt-5-mini";
    const fallbackModel = process.env.AI_FALLBACK_MODEL || "gpt-4.1-mini";
    const reasoningEffort = process.env.AI_REASONING_EFFORT || "minimal";
    const maxOutputTokens = Math.max(
      Number(process.env.AI_MAX_OUTPUT_TOKENS || "8192"),
      4096
    );

    if (!apiKey) {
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
    const timeSeriesSchema = detectTimeSeriesSchema(
      enforcedSample.sampleData,
      totalCount
    );

    // Zaman serisi tespit edilirse OpenAI'a hiç istek atmadan (0 token, anında) hazır şablonu döndür
    if (timeSeriesSchema) {
      const title = entityLabel || "Yıllara Göre Trend";
      const subtitle =
        (body.prompt || "").trim().slice(0, 140) ||
        "Zaman serisi dağılımı ve dönem özeti";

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

      return NextResponse.json<VisualizeResponsePayload>(
        {
          success: true,
          code: instantCode,
          title,
          summary: subtitle,
        },
        { status: 200 }
      );
    }

    const sampleJsonText = JSON.stringify(enforcedSample.sampleData, null, 2);

    const buildUserInput = (extraFixNote?: string) =>
      [
        `Soru: ${body.prompt || "Bu JSON verisini görselleştir."}`,
        entityLabel ? `Kaynak: ${entityLabel}` : null,
        `Veri Şekli: ${shape === "single-object" ? "Tekil JSON nesnesi" : `JSON listesi (toplam ${totalCount} kayıt)`}`,
        extraFixNote || null,
        `Örnek JSON (${shape === "single-object" ? "tekil" : `ilk ${enforcedSample.sampleCount}`}):\n${sampleJsonText}`,
      ]
        .filter(Boolean)
        .join("\n\n");

    let aiResult = await callOpenAiResponses({
      apiKey,
      baseUrl,
      model: primaryModel,
      reasoningEffort,
      maxOutputTokens,
      userInput: buildUserInput(),
    });

    let cleaned = aiResult.ok && aiResult.text.trim() ? cleanGeneratedCode(aiResult.text) : null;
    let syntaxError = cleaned ? validateGeneratedSyntax(cleaned.code) : "Boş çıktı";

    if (!aiResult.ok || aiResult.incomplete || !cleaned || syntaxError) {
      const retryModel =
        fallbackModel && fallbackModel !== primaryModel ? fallbackModel : primaryModel;

      const fixNote = aiResult.incomplete
        ? "DİKKAT: Önceki çıktı token sınırında yarım kesildi! Kodu daha özlü (120-180 satır) yaz ve tüm etiketleri eksiksiz kapat."
        : syntaxError
          ? `DİKKAT: Önceki üretimde sözdizimi hatası oluştu (${syntaxError}). Geçerli, eksiksiz TSX/JSX üret.`
          : undefined;

      aiResult = await callOpenAiResponses({
        apiKey,
        baseUrl,
        model: retryModel,
        reasoningEffort: retryModel === primaryModel ? reasoningEffort : "",
        maxOutputTokens: Math.max(maxOutputTokens, 8192),
        userInput: buildUserInput(fixNote),
      });

      if (aiResult.ok && aiResult.text.trim()) {
        cleaned = cleanGeneratedCode(aiResult.text);
        syntaxError = validateGeneratedSyntax(cleaned.code);
      }
    }

    if (!aiResult.ok || !cleaned || syntaxError) {
      return NextResponse.json<VisualizeResponsePayload>(
        {
          success: false,
          code: "",
          summary: "",
          title: "",
          error: aiResult.errorMessage || "Dashboard oluşturulamadı.",
        },
        { status: 502 }
      );
    }

    return NextResponse.json<VisualizeResponsePayload>(
      {
        success: true,
        code: cleaned.code,
        title: cleaned.title,
        summary: cleaned.summary,
      },
      { status: 200 }
    );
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
