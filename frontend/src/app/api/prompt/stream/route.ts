import http from "node:http";
import https from "node:https";
import { NextRequest } from "next/server";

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

function openBackendStream(
  targetUrl: string,
  payload: string,
  clientIp: string | null = null,
  onRequestCreated?: (req: http.ClientRequest) => void,
  maxRedirects = 3
): Promise<http.IncomingMessage> {
  return new Promise((resolve, reject) => {
    const parsed = new URL(targetUrl);
    const isHttps = parsed.protocol === "https:";
    const transport = isHttps ? https : http;

    const req = transport.request(
      {
        hostname: parsed.hostname,
        port: parsed.port || (isHttps ? 443 : 80),
        path: `${parsed.pathname}${parsed.search}`,
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          Accept: "text/event-stream",
          "Content-Length": Buffer.byteLength(payload),
          ...(clientIp ? { "X-Forwarded-For": clientIp } : {}),
        },
        timeout: 150000,
        ...(isHttps && allowLocalSelfSigned(parsed) ? { rejectUnauthorized: false } : {}),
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
          openBackendStream(nextUrl, payload, clientIp, onRequestCreated, maxRedirects - 1)
            .then(resolve)
            .catch(reject);
          return;
        }

        if (status < 200 || status >= 300) {
          res.resume();
          reject(new Error(`İstek başarısız oldu (HTTP ${status}).`));
          return;
        }

        resolve(res);
      }
    );

    onRequestCreated?.(req);

    req.on("timeout", () => req.destroy(new Error("Sunucu yanıt süresi aşıldı.")));
    req.on("error", reject);

    req.write(payload);
    req.end();
  });
}

function allowLocalSelfSigned(url: URL): boolean {
  return isLocalhostUrl(url);
}

function extractPromptInput(body: { prompt?: unknown; Prompt?: unknown } | null): string {
  if (!body) return "";
  if (typeof body.prompt === "string") return body.prompt.trim();
  if (typeof body.Prompt === "string") return body.Prompt.trim();
  return "";
}

export async function POST(request: NextRequest) {
  const body = (await request.json().catch(() => null)) as {
    prompt?: unknown;
    Prompt?: unknown;
  } | null;

  const prompt = extractPromptInput(body);
  if (!prompt) {
    return new Response(
      `event: result\ndata: ${JSON.stringify({ success: false, message: "Prompt boş olamaz." })}\n\n`,
      {
        status: 400,
        headers: { "Content-Type": "text/event-stream; charset=utf-8" },
      }
    );
  }

  const targetUrl = `${getBackendBaseUrl()}/api/prompt/stream`;
  const clientIp = extractClientIp(request);
  const encoder = new TextEncoder();
  let activeReq: http.ClientRequest | null = null;

  const stream = new ReadableStream<Uint8Array>({
    async start(controller) {
      try {
        const backendRes = await openBackendStream(
          targetUrl,
          JSON.stringify({ prompt }),
          clientIp,
          (req) => {
            activeReq = req;
          }
        );

        backendRes.on("data", (chunk: Buffer) => {
          controller.enqueue(new Uint8Array(chunk));
        });
        backendRes.on("end", () => controller.close());
        backendRes.on("error", (err) => {
          const msg =
            err instanceof Error && err.message.trim()
              ? err.message
              : "Akış hatası oluştu.";
          controller.enqueue(
            encoder.encode(
              `event: result\ndata: ${JSON.stringify({ success: false, message: msg })}\n\n`
            )
          );
          controller.close();
        });
      } catch (err) {
        const msg =
          err instanceof Error && err.message.trim()
            ? err.message
            : `Sunucuya bağlanılamadı (${targetUrl}).`;
        controller.enqueue(
          encoder.encode(
            `event: result\ndata: ${JSON.stringify({ success: false, message: msg })}\n\n`
          )
        );
        controller.close();
      }
    },
    cancel() {
      activeReq?.destroy();
    },
  });

  return new Response(stream, {
    headers: {
      "Content-Type": "text/event-stream; charset=utf-8",
      "Cache-Control": "no-cache, no-transform",
      Connection: "keep-alive",
    },
  });
}
