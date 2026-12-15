import http from "node:http";
import https from "node:https";
import { NextRequest, NextResponse } from "next/server";
import type { BackendPromptResponse } from "@/types/chat";

function trimTrailingSlashes(value: string): string {
  let end = value.length;
  while (end > 0 && value[end - 1] === "/") {
    end -= 1;
  }
  return value.slice(0, end);
}

function getBackendBaseUrl(): string {
  const configured =
    process.env.BACKEND_API_URL ||
    process.env.NEXT_PUBLIC_API_URL ||
    "http://localhost:5208";
  return trimTrailingSlashes(configured);
}

function isLocalhostUrl(url: URL): boolean {
  return (
    url.hostname === "localhost" ||
    url.hostname === "127.0.0.1" ||
    url.hostname === "::1"
  );
}

function extractClientIp(request: NextRequest): string | null {
  const forwardedFor = request.headers.get("x-forwarded-for");
  if (forwardedFor) {
    const first = forwardedFor.split(",")[0]?.trim();
    if (first) return first;
  }

  const realIp = request.headers.get("x-real-ip")?.trim();
  return realIp || null;
}

/**
 * Geliştirme ortamında ASP.NET Core'un http://localhost:5208 -> https://localhost:7250
 * yönlendirmesindeki self-signed sertifika hatasını (DEPTH_ZERO_SELF_SIGNED_CERT)
 * yalnızca localhost hedeflerinde güvenli biçimde aşar.
 */
function postJsonWithDevLocalTls(
  targetUrl: string,
  payload: string,
  clientIp: string | null = null,
  maxRedirects = 3
): Promise<{ status: number; body: string }> {
  return new Promise((resolve, reject) => {
    const parsed = new URL(targetUrl);
    const isHttps = parsed.protocol === "https:";
    const allowLocalSelfSigned = isLocalhostUrl(parsed);

    const transport = isHttps ? https : http;
    const req = transport.request(
      {
        hostname: parsed.hostname,
        port: parsed.port || (isHttps ? 443 : 80),
        path: `${parsed.pathname}${parsed.search}`,
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json",
          "Content-Length": Buffer.byteLength(payload),
          ...(clientIp ? { "X-Forwarded-For": clientIp } : {}),
        },
        timeout: 60000,
        ...(isHttps && allowLocalSelfSigned ? { rejectUnauthorized: false } : {}),
      },
      (res) => {
        const status = res.statusCode ?? 500;
        const location = res.headers.location;

        if (
          location &&
          [301, 302, 303, 307, 308].includes(status) &&
          maxRedirects > 0
        ) {
          res.resume();
          const nextUrl = new URL(location, parsed).toString();
          postJsonWithDevLocalTls(nextUrl, payload, clientIp, maxRedirects - 1)
            .then(resolve)
            .catch(reject);
          return;
        }

        const chunks: Buffer[] = [];
        res.on("data", (chunk: Buffer) => chunks.push(chunk));
        res.on("end", () => {
          resolve({
            status,
            body: Buffer.concat(chunks).toString("utf8"),
          });
        });
      }
    );

    req.on("timeout", () => {
      const err = new Error("TimeoutError");
      err.name = "TimeoutError";
      req.destroy(err);
    });

    req.on("error", reject);
    req.write(payload);
    req.end();
  });
}

function pickBooleanField(
  obj: Record<string, unknown>,
  lowerKey: string,
  pascalKey: string,
  fallback: boolean
): boolean {
  if (typeof obj[lowerKey] === "boolean") return obj[lowerKey];
  if (typeof obj[pascalKey] === "boolean") return obj[pascalKey];
  return fallback;
}

function pickStringField(
  obj: Record<string, unknown>,
  lowerKey: string,
  pascalKey: string
): string | null {
  if (typeof obj[lowerKey] === "string") return obj[lowerKey];
  if (typeof obj[pascalKey] === "string") return obj[pascalKey];
  return null;
}

function pickDataField(obj: Record<string, unknown>): unknown {
  if ("data" in obj) return obj.data;
  if ("Data" in obj) return obj.Data;
  return null;
}

function isPromptResponseShape(obj: Record<string, unknown>): boolean {
  return (
    "success" in obj ||
    "Success" in obj ||
    "data" in obj ||
    "Data" in obj ||
    "generatedQuery" in obj ||
    "GeneratedQuery" in obj
  );
}

function extractProblemDetailsMessage(raw: unknown): string | null {
  if (!raw || typeof raw !== "object" || Array.isArray(raw)) {
    return null;
  }

  const obj = raw as Record<string, unknown>;

  if (obj.errors && typeof obj.errors === "object" && !Array.isArray(obj.errors)) {
    for (const value of Object.values(obj.errors as Record<string, unknown>)) {
      if (Array.isArray(value)) {
        const first = value.find((item): item is string => typeof item === "string" && item.trim().length > 0);
        if (first) return first;
      }
    }
  }

  const detail = pickStringField(obj, "detail", "Detail");
  if (detail && detail.trim().length > 0) return detail;

  const title = pickStringField(obj, "title", "Title");
  if (title && title.trim().length > 0) return title;

  return null;
}

function extractPromptInput(body: { prompt?: unknown; Prompt?: unknown } | null): string {
  if (!body) return "";
  if (typeof body.prompt === "string") return body.prompt.trim();
  if (typeof body.Prompt === "string") return body.Prompt.trim();
  return "";
}

function normalizeBackendPayload(raw: unknown): BackendPromptResponse {
  if (raw === null || raw === undefined) {
    return {
      success: false,
      message: "Sunucu boş yanıt döndürdü.",
      data: null,
    };
  }

  if (Array.isArray(raw)) {
    return { success: true, message: "", data: raw };
  }

  if (typeof raw !== "object") {
    return { success: true, message: "", data: raw };
  }

  const obj = raw as Record<string, unknown>;
  if (!isPromptResponseShape(obj)) {
    return { success: true, message: "", data: obj };
  }

  const entityTypeVal =
    (obj.entityType as string | number | null | undefined) ??
    (obj.EntityType as string | number | null | undefined) ??
    null;

  return {
    success: pickBooleanField(obj, "success", "Success", true),
    message: pickStringField(obj, "message", "Message") ?? "",
    entityType: entityTypeVal,
    generatedQuery: pickStringField(obj, "generatedQuery", "GeneratedQuery"),
    data: pickDataField(obj),
  };
}

export async function POST(request: NextRequest) {
  try {
    const body = (await request.json().catch(() => null)) as {
      prompt?: unknown;
      Prompt?: unknown;
    } | null;

    const prompt = extractPromptInput(body);
    if (!prompt) {
      return NextResponse.json(
        {
          success: false,
          message: "Prompt boş olamaz.",
        },
        { status: 400 }
      );
    }

    const baseUrl = getBackendBaseUrl();
    const targetUrl = `${baseUrl}/api/prompt`;
    const clientIp = extractClientIp(request);

    // PromptController.Post([FromBody] PromptRequest request) ile uyumlu istek
    const backendResponse = await postJsonWithDevLocalTls(
      targetUrl,
      JSON.stringify({ prompt }),
      clientIp
    );

    let parsed: unknown = null;
    if (backendResponse.body.trim()) {
      try {
        parsed = JSON.parse(backendResponse.body);
      } catch {
        parsed = { success: false, message: backendResponse.body };
      }
    }

    if (backendResponse.status < 200 || backendResponse.status >= 300) {
      const problemMessage = extractProblemDetailsMessage(parsed);
      const normalizedError = normalizeBackendPayload(parsed);
      return NextResponse.json(
        {
          success: false,
          message:
            problemMessage ||
            normalizedError.message ||
            `İstek başarısız oldu (HTTP ${backendResponse.status}).`,
        },
        { status: backendResponse.status }
      );
    }

    return NextResponse.json(normalizeBackendPayload(parsed), { status: 200 });
  } catch (error) {
    const baseUrl = getBackendBaseUrl();
    const message =
      error instanceof Error && error.name === "TimeoutError"
        ? "Sunucu yanıt süresi aşıldı."
        : `Sunucuya bağlanılamadı (${baseUrl}/api/prompt).`;

    return NextResponse.json(
      {
        success: false,
        message,
      },
      { status: 502 }
    );
  }
}
