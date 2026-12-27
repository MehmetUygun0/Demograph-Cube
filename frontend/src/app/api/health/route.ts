import { NextResponse } from "next/server";

export const dynamic = "force-dynamic";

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

/**
 * Proxies health check requests to the backend `/api/health` endpoint
 * so external clients can verify overall service & database health.
 */
export async function GET() {
  const targetUrl = `${getBackendBaseUrl()}/api/health`;

  try {
    const response = await fetch(targetUrl, {
      method: "GET",
      cache: "no-store",
      signal: AbortSignal.timeout(5000),
    });

    const data = await response.json().catch(() => null);
    if (!data) {
      return NextResponse.json(
        { status: response.ok ? "Healthy" : "Unhealthy" },
        { status: response.status }
      );
    }

    return NextResponse.json(data, { status: response.status });
  } catch {
    return NextResponse.json(
      {
        status: "Unhealthy",
        service: "DemographCube.Frontend",
        checks: { backend: "Unreachable" },
      },
      { status: 503 }
    );
  }
}
