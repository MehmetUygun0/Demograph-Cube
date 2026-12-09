"use client";

import React, { useMemo, useState } from "react";
import { AlertCircle, Expand, X } from "lucide-react";
import { compileDynamicDashboard } from "@/lib/dynamicDashboard";

interface ErrorBoundaryProps {
  resetKey: string;
  fallback: React.ReactNode;
  children: React.ReactNode;
}

interface ErrorBoundaryState {
  hasError: boolean;
}

class DashboardErrorBoundary extends React.Component<
  ErrorBoundaryProps,
  ErrorBoundaryState
> {
  constructor(props: ErrorBoundaryProps) {
    super(props);
    this.state = { hasError: false };
  }

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }

  componentDidUpdate(prevProps: ErrorBoundaryProps) {
    if (prevProps.resetKey !== this.props.resetKey && this.state.hasError) {
      this.setState({ hasError: false });
    }
  }

  render() {
    if (this.state.hasError) {
      return this.props.fallback;
    }
    return this.props.children;
  }
}

interface DynamicDashboardRendererProps {
  code: string;
  title?: string;
  summary?: string;
  data: unknown;
}

export default function DynamicDashboardRenderer({
  code,
  title,
  summary,
  data,
}: DynamicDashboardRendererProps) {
  const [isFullscreen, setIsFullscreen] = useState(false);

  const compiled = useMemo(() => compileDynamicDashboard(code), [code]);

  const errorView = (
    <div className="flex items-center gap-2.5 rounded-2xl border border-rose-500/25 bg-rose-500/10 px-4 py-3 text-sm text-rose-700 dark:text-rose-200">
      <AlertCircle className="h-4 w-4 shrink-0 text-rose-500" />
      <span>Görselleştirme şu anda görüntülenemedi.</span>
    </div>
  );

  if (!compiled.Component || compiled.error) {
    return errorView;
  }

  const LiveComponent = compiled.Component;

  const content = (
    <div className="overflow-hidden rounded-3xl border border-slate-200/80 bg-slate-50/60 dark:border-zinc-800 dark:bg-[#171819]">
      {(title || summary) && (
        <div className="flex items-start justify-between gap-3 border-b border-slate-200/70 bg-white/80 px-5 py-3.5 dark:border-zinc-800 dark:bg-[#1e1f20]/80">
          <div className="min-w-0 flex-1">
            {title && (
              <h3 className="text-sm font-semibold text-slate-900 dark:text-zinc-100">
                {title}
              </h3>
            )}
            {summary && (
              <p className="mt-0.5 text-xs text-slate-500 dark:text-zinc-400">
                {summary}
              </p>
            )}
          </div>
          <button
            type="button"
            onClick={() => setIsFullscreen((v) => !v)}
            title={isFullscreen ? "Küçült" : "Tam ekran"}
            className="rounded-full p-1.5 text-slate-500 transition hover:bg-slate-100 hover:text-slate-800 dark:text-zinc-400 dark:hover:bg-zinc-800 dark:hover:text-zinc-100"
          >
            {isFullscreen ? <X className="h-4 w-4" /> : <Expand className="h-4 w-4" />}
          </button>
        </div>
      )}

      <div className="dc-live-dashboard p-4 sm:p-5">
        <DashboardErrorBoundary resetKey={code} fallback={errorView}>
          <LiveComponent data={data} />
        </DashboardErrorBoundary>
      </div>
    </div>
  );

  if (isFullscreen) {
    return (
      <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-sm sm:p-6">
        <div className="max-h-[92vh] w-full max-w-6xl overflow-y-auto rounded-3xl">
          {content}
        </div>
      </div>
    );
  }

  return content;
}
