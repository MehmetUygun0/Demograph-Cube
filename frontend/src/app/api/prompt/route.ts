import http from "node:http";
import https from "node:https";
import { NextRequest, NextResponse } from "next/server";
import type { BackendPromptResponse } from "@/types/chat";

function getBackendBaseUrl(): string {
  const configured =
    process.env.BACKEND_API_URL ||
    process.env.NEXT_PUBLIC_API_URL ||
    "http://localhost:5208";
  return configured.replace(/\/+$/, "");
}

function isLocalhostUrl(url: URL): boolean {
  return (
    url.hostname === "localhost" ||
    url.hostname === "127.0.0.1" ||
    url.hostname === "::1"
  );
}

/**
 * Geliştirme ortamında ASP.NET Core'un http://localhost:5208 -> https://localhost:7250
 * yönlendirmesindeki self-signed sertifika hatasını (DEPTH_ZERO_SELF_SIGNED_CERT)
 * yalnızca localhost hedeflerinde güvenli biçimde aşar.
 */
function postJsonWithDevLocalTls(
  targetUrl: string,
  payload: string,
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
          postJsonWithDevLocalTls(nextUrl, payload, maxRedirects - 1)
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

function normalizeBackendPayload(raw: unknown): BackendPromptResponse {
  if (raw === null || raw === undefined) {
    return {
      success: false,
      message: "Sunucu boş yanıt döndürdü.",
      data: null,
    };
  }

  if (Array.isArray(raw)) {
    return {
      success: true,
      message: "",
      data: raw,
    };
  }

  if (typeof raw === "object") {
    const obj = raw as Record<string, unknown>;
    const hasPromptResponseShape =
      "success" in obj ||
      "Success" in obj ||
      "data" in obj ||
      "Data" in obj ||
      "generatedQuery" in obj ||
      "GeneratedQuery" in obj;

    if (hasPromptResponseShape) {
      const successVal =
        typeof obj.success === "boolean"
          ? obj.success
          : typeof obj.Success === "boolean"
            ? obj.Success
            : true;

      const messageVal =
        typeof obj.message === "string"
          ? obj.message
          : typeof obj.Message === "string"
            ? obj.Message
            : "";

      const entityTypeVal =
        (obj.entityType as string | number | null | undefined) ??
        (obj.EntityType as string | number | null | undefined) ??
        null;

      const generatedQueryVal =
        typeof obj.generatedQuery === "string"
          ? obj.generatedQuery
          : typeof obj.GeneratedQuery === "string"
            ? obj.GeneratedQuery
            : null;

      const dataVal = "data" in obj ? obj.data : "Data" in obj ? obj.Data : null;

      return {
        success: successVal,
        message: messageVal,
        entityType: entityTypeVal,
        generatedQuery: generatedQueryVal,
        data: dataVal,
      };
    }

    // Doğrudan tekil JSON nesnesi döndüyse
    return {
      success: true,
      message: "",
      data: obj,
    };
  }

  return {
    success: true,
    message: "",
    data: raw,
  };
}

export async function POST(request: NextRequest) {
  try {
    const body = (await request.json().catch(() => null)) as {
      prompt?: unknown;
      Prompt?: unknown;
    } | null;

    const rawPrompt =
      typeof body?.prompt === "string"
        ? body.prompt
        : typeof body?.Prompt === "string"
          ? body.Prompt
          : "";

    const prompt = rawPrompt.trim();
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

    // PromptController.Post([FromBody] PromptRequest request) ile uyumlu istek
    const backendResponse = await postJsonWithDevLocalTls(
      targetUrl,
      JSON.stringify({ prompt })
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
      const normalizedError = normalizeBackendPayload(parsed);
      return NextResponse.json(
        {
          success: false,
          message:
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
