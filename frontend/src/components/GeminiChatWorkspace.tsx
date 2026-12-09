"use client";

import React, { useCallback, useEffect, useRef, useState } from "react";
import {
  AlertCircle,
  ArrowUp,
  Loader2,
  Menu,
  MessageSquare,
  Moon,
  Plus,
  Sparkles,
  Sun,
  Trash2,
} from "lucide-react";
import DynamicDashboardRenderer from "@/components/DynamicDashboardRenderer";
import { extractJsonSample } from "@/lib/jsonSampler";
import type {
  BackendPromptResponse,
  ChatMessage,
  ChatSession,
  VisualizeResponsePayload,
} from "@/types/chat";

const STORAGE_KEY = "demograph-cube-chat-sessions-v2";
const THEME_KEY = "demograph-cube-theme-v1";

const ROTATING_PROMPTS = [
  "1990–2020 yılları arasında her yılın Ocak ve Temmuz aylarındaki doğum ve vefat sayılarını cinsiyet kırılımıyla getir.",
  "Doğumların ve vefatların hangi mevsimlerde ve hangi aylarda en yüksek seviyeye ulaştığını sırala.",
  "29 Ekim'de doğmuş kaç kişi var, bunların kaçı hayatta?",
  "Yılın en çok doğum günü kutlanan ilk 10 günü hangileri?",
  "Vefat yılına, cinsiyete ve memleket iline göre ortalama yaşam süresi yıllar içinde nasıl değişmiş?",
  "Erzurum veya Trabzon kütüğüne kayıtlı hayatta olan kişiler en çok hangi 5 ile göç etmiş?",
  "Net göç (gelen eksi giden) bakımından en çok göç alan ilk 10 il",
  "Ankara'da ikamet edenlerin sayıca kaçı Ankara kütüğüne, kaçı diğer illerin kütüğüne kayıtlı?",
  "1950'den günümüze her yıl için çocuk sahibi olan annelerin ve babaların ortalama yaşı nasıl değişmiş?",
  "2010 yılında Türkiye'de en çok verilen ilk 10 kadın ve erkek ismi nedir?",
  "'Alparslan' isminin yıllara göre yükseliş trendini göster.",
  "En genç ve en yaşlı nüfusa sahip iller hangileri? Her ilde 0-14, 15-24, 25-44, 45-64 ve 65+ yaş gruplarında kaç kişi yaşıyor?",
  "1960, 1975 ve 1990 doğumlu annelerin illere göre ortalama çocuk sayısı ne kadar düşmüş?",
  "İlk çocuğunu 2000 yılında doğuran annelerin illere göre toplam çocuk ortalaması nedir?",
];

let fallbackIdCounter = 0;

function createId(): string {
  if (typeof crypto !== "undefined") {
    if (typeof crypto.randomUUID === "function") {
      return crypto.randomUUID();
    }
    if (typeof crypto.getRandomValues === "function") {
      const bytes = new Uint8Array(8);
      crypto.getRandomValues(bytes);
      const hex = Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
      return `${Date.now()}-${hex}`;
    }
  }
  fallbackIdCounter += 1;
  return `${Date.now()}-${fallbackIdCounter}`;
}

function createInitialPlaceholderSession(): ChatSession {
  return {
    id: "initial-session",
    title: "Yeni Sohbet",
    updatedAt: "",
    messages: [],
  };
}

function createEmptySession(): ChatSession {
  return {
    id: createId(),
    title: "Yeni Sohbet",
    updatedAt: new Date().toISOString(),
    messages: [],
  };
}

function parseSseEventBlock(rawEvent: string): { eventName: string; dataLine: string } {
  let eventName = "message";
  let dataLine = "";
  for (const line of rawEvent.split("\n")) {
    if (line.startsWith("event:")) {
      eventName = line.slice(6).trim();
    } else if (line.startsWith("data:")) {
      dataLine += line.slice(5).trim();
    }
  }
  return { eventName, dataLine };
}

async function consumePromptStream(
  promptText: string,
  onStatus: (message: string) => void
): Promise<BackendPromptResponse> {
  const promptApiRes = await fetch("/api/prompt/stream", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ prompt: promptText }),
  });

  if (!promptApiRes.body) {
    throw new Error(`İstek başarısız oldu (HTTP ${promptApiRes.status}).`);
  }

  const reader = promptApiRes.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";
  let backendRes: BackendPromptResponse | null = null;

  while (true) {
    const { done, value } = await reader.read();
    if (done) break;

    buffer += decoder.decode(value, { stream: true });
    const events = buffer.split("\n\n");
    buffer = events.pop() ?? "";

    for (const rawEvent of events) {
      const { eventName, dataLine } = parseSseEventBlock(rawEvent);
      if (!dataLine) continue;
      const parsed = JSON.parse(dataLine);

      if (eventName === "status" && typeof parsed?.message === "string") {
        onStatus(parsed.message);
      } else if (eventName === "result") {
        backendRes = parsed as BackendPromptResponse;
      }
    }
  }

  if (!backendRes) {
    throw new Error("Sunucudan sonuç alınamadı.");
  }
  return backendRes;
}

export default function GeminiChatWorkspace() {
  const [sessions, setSessions] = useState<ChatSession[]>(() => [
    createInitialPlaceholderSession(),
  ]);
  const [activeSessionId, setActiveSessionId] = useState<string>("initial-session");
  const [hasHydratedStorage, setHasHydratedStorage] = useState(false);
  const [input, setInput] = useState("");
  const [isSending, setIsSending] = useState(false);
  const [sidebarOpen, setSidebarOpen] = useState(true);
  const [isDark, setIsDark] = useState(true);
  const [rotatingIndex, setRotatingIndex] = useState(0);
  const [isTickerPaused, setIsTickerPaused] = useState(false);

  const messagesEndRef = useRef<HTMLDivElement>(null);
  const textareaRef = useRef<HTMLTextAreaElement>(null);

  useEffect(() => {
    if (isTickerPaused) return;
    const interval = setInterval(() => {
      setRotatingIndex((prev) => (prev + 1) % ROTATING_PROMPTS.length);
    }, 2000);
    return () => clearInterval(interval);
  }, [isTickerPaused]);

  useEffect(() => {
    let cancelled = false;
    queueMicrotask(() => {
      if (cancelled) return;
      try {
        if (window.innerWidth < 1024) {
          setSidebarOpen(false);
        }

        const savedTheme = localStorage.getItem(THEME_KEY);
        if (savedTheme === "light") {
          setIsDark(false);
          document.documentElement.classList.remove("dark");
        } else {
          setIsDark(true);
          document.documentElement.classList.add("dark");
        }

        const savedSessions = localStorage.getItem(STORAGE_KEY);
        if (savedSessions) {
          const parsed = JSON.parse(savedSessions) as ChatSession[];
          if (Array.isArray(parsed) && parsed.length > 0) {
            setSessions(parsed);
            setActiveSessionId(parsed[0].id);
            setHasHydratedStorage(true);
            return;
          }
        }
      } catch {
        // ignore storage errors
      }
      const fresh = createEmptySession();
      setSessions([fresh]);
      setActiveSessionId(fresh.id);
      setHasHydratedStorage(true);
    });

    return () => {
      cancelled = true;
    };
  }, []);

  useEffect(() => {
    if (!hasHydratedStorage || sessions.length === 0) return;
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(sessions.slice(0, 15)));
    } catch {
      try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(sessions.slice(0, 5)));
      } catch {
        // ignore
      }
    }
  }, [hasHydratedStorage, sessions]);

  const activeSession =
    sessions.find((s) => s.id === activeSessionId) ?? sessions[0] ?? null;

  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [activeSession?.messages.length, isSending]);

  useEffect(() => {
    const el = textareaRef.current;
    if (!el) return;
    el.style.height = "auto";
    el.style.height = `${Math.min(el.scrollHeight, 180)}px`;
  }, [input]);

  const toggleTheme = () => {
    const nextDark = !isDark;
    setIsDark(nextDark);
    if (nextDark) {
      document.documentElement.classList.add("dark");
      localStorage.setItem(THEME_KEY, "dark");
    } else {
      document.documentElement.classList.remove("dark");
      localStorage.setItem(THEME_KEY, "light");
    }
  };

  const handleNewChat = () => {
    const fresh = createEmptySession();
    setSessions((prev) => [fresh, ...prev]);
    setActiveSessionId(fresh.id);
    setInput("");
  };

  const handleDeleteSession = (id: string, e: React.MouseEvent) => {
    e.stopPropagation();
    setSessions((prev) => {
      const remaining = prev.filter((s) => s.id !== id);
      if (remaining.length === 0) {
        const fresh = createEmptySession();
        setActiveSessionId(fresh.id);
        return [fresh];
      }
      if (activeSessionId === id) {
        setActiveSessionId(remaining[0].id);
      }
      return remaining;
    });
  };

  const updateAssistantMessage = useCallback(
    (sessionId: string, messageId: string, patch: Partial<ChatMessage>) => {
      setSessions((prev) =>
        prev.map((session) => {
          if (session.id !== sessionId) return session;
          return {
            ...session,
            updatedAt: new Date().toISOString(),
            messages: session.messages.map((msg) =>
              msg.id === messageId ? { ...msg, ...patch } : msg
            ),
          };
        })
      );
    },
    []
  );

  const sendPrompt = useCallback(
    async (promptText: string) => {
      const trimmedPrompt = promptText.trim();
      if (!trimmedPrompt || isSending || !activeSession) return;

      const currentSessionId = activeSession.id;
      const userMsgId = createId();
      const assistantMsgId = createId();
      const now = new Date().toISOString();

      const userMessage: ChatMessage = {
        id: userMsgId,
        role: "user",
        content: trimmedPrompt,
        createdAt: now,
      };

      const assistantPlaceholder: ChatMessage = {
        id: assistantMsgId,
        role: "assistant",
        content: "",
        createdAt: now,
        status: "loading",
        statusText: "Gerekli tablo bulunuyor...",
      };

      setSessions((prev) =>
        prev.map((session) => {
          if (session.id !== currentSessionId) return session;
          const isFirst = session.messages.length === 0;
          return {
            ...session,
            title: isFirst ? trimmedPrompt.slice(0, 48) : session.title,
            updatedAt: now,
            messages: [...session.messages, userMessage, assistantPlaceholder],
          };
        })
      );

      setInput("");
      setIsSending(true);

      try {
        // 1. Backend SSE (/api/prompt/stream) üzerinden adım adım durum + sonucu al
        const backendRes = await consumePromptStream(trimmedPrompt, (statusMessage) => {
          updateAssistantMessage(currentSessionId, assistantMsgId, {
            statusText: statusMessage,
          });
        });

        if (!backendRes.success) {
          updateAssistantMessage(currentSessionId, assistantMsgId, {
            status: "error",
            error: backendRes.message || "Sorgu işlenemedi.",
          });
          return;
        }

        const rawData = backendRes.data;
        const sampleInfo = extractJsonSample(rawData);

        if (sampleInfo.shape === "empty") {
          updateAssistantMessage(currentSessionId, assistantMsgId, {
            status: "error",
            error:
              "Bu sorgu için veri bulunamadı. Lütfen küçük/büyük 'ı' ve 'İ' harflerine dikkat ederek tekrar deneyin.",
          });
          return;
        }

        updateAssistantMessage(currentSessionId, assistantMsgId, {
          statusText: "Sonuçlar geldi, uygun grafik ve tablolar oluşturuluyor...",
        });

        // 2. İlk 2 JSON örneğini (veya tekil JSON nesnesini) AI'a gönderip dashboard üret
        const vizRes = await fetch("/api/visualize", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            prompt: trimmedPrompt,
            sampleData: sampleInfo.sampleData,
            shape: sampleInfo.shape,
            isArray: sampleInfo.isArray,
            totalCount: sampleInfo.totalCount,
            fields: sampleInfo.fields,
            entityType: backendRes.entityType,
          }),
        });

        const vizPayload = (await vizRes.json().catch(() => ({
          success: false,
          code: "",
          title: "",
          summary: "",
          error: "Görselleştirme oluşturulamadı.",
        }))) as VisualizeResponsePayload;

        if (!vizPayload.success || !vizPayload.code) {
          updateAssistantMessage(currentSessionId, assistantMsgId, {
            status: "error",
            error: vizPayload.error || "Görselleştirme oluşturulamadı.",
          });
          return;
        }

        updateAssistantMessage(currentSessionId, assistantMsgId, {
          status: "done",
          rawData,
          visualization: {
            code: vizPayload.code,
            title: vizPayload.title,
            summary: vizPayload.summary,
          },
          error: undefined,
        });
      } catch (err) {
        updateAssistantMessage(currentSessionId, assistantMsgId, {
          status: "error",
          error:
            err instanceof Error ? err.message : "Beklenmeyen bir hata oluştu.",
        });
      } finally {
        setIsSending(false);
      }
    },
    [activeSession, isSending, updateAssistantMessage]
  );

  const handleSubmit = async (e?: React.FormEvent) => {
    e?.preventDefault();
    if (!input.trim() || isSending) return;
    await sendPrompt(input);
  };

  const messages = activeSession?.messages ?? [];

  return (
    <div className="flex h-screen w-full overflow-hidden bg-white text-slate-900 dark:bg-[#131314] dark:text-[#e3e3e3]">
      {/* Sol Kenar Çubuğu */}
      <aside
        className={`${
          sidebarOpen ? "w-64 translate-x-0" : "w-0 -translate-x-full overflow-hidden"
        } fixed inset-y-0 left-0 z-30 flex shrink-0 flex-col border-r border-slate-200/70 bg-[#f0f4f9] transition-all duration-200 dark:border-zinc-800/70 dark:bg-[#1e1f20] lg:static lg:translate-x-0`}
      >
        <div className="flex items-center justify-between px-3 py-3">
          <button
            type="button"
            onClick={() => setSidebarOpen(false)}
            className="rounded-full p-2 text-slate-600 transition hover:bg-slate-200/70 dark:text-zinc-300 dark:hover:bg-zinc-800"
            title="Kenar çubuğunu gizle"
          >
            <Menu className="h-5 w-5" />
          </button>
        </div>

        <div className="px-3 pb-4">
          <button
            type="button"
            onClick={handleNewChat}
            className="flex w-full items-center gap-2.5 rounded-full bg-[#dfe6f0] px-4 py-2.5 text-sm font-medium text-slate-800 transition hover:bg-[#d3dceb] dark:bg-[#282a2c] dark:text-zinc-100 dark:hover:bg-[#333639]"
          >
            <Plus className="h-4 w-4" />
            <span>Yeni Sohbet</span>
          </button>
        </div>

        <div className="flex-1 overflow-y-auto px-3 pb-4">
          <div className="px-2 pb-2 text-[11px] font-medium text-slate-500 dark:text-zinc-400">
            Son Sohbetler
          </div>
          <div className="space-y-1">
            {sessions.map((session) => {
              const isActive = session.id === activeSession?.id;
              return (
                <div
                  key={session.id}
                  className={`group flex items-center justify-between gap-2 rounded-full px-3.5 py-2 text-xs transition ${
                    isActive
                      ? "bg-[#d3e3fd] font-medium text-blue-950 dark:bg-[#004a77]/60 dark:text-blue-100"
                      : "text-slate-700 hover:bg-slate-200/70 dark:text-zinc-300 dark:hover:bg-zinc-800/70"
                  }`}
                >
                  <button
                    type="button"
                    onClick={() => setActiveSessionId(session.id)}
                    className="flex min-w-0 flex-1 items-center gap-2.5 text-left"
                  >
                    <MessageSquare className="h-3.5 w-3.5 shrink-0 opacity-75" />
                    <span className="truncate">{session.title}</span>
                  </button>
                  <button
                    type="button"
                    onClick={(e) => handleDeleteSession(session.id, e)}
                    title="Sohbeti sil"
                    className="rounded-full p-1 opacity-0 transition hover:bg-black/10 group-hover:opacity-100 dark:hover:bg-white/10"
                  >
                    <Trash2 className="h-3 w-3" />
                  </button>
                </div>
              );
            })}
          </div>
        </div>
      </aside>

      {sidebarOpen && (
        <button
          type="button"
          aria-label="Kenar çubuğunu kapat"
          onClick={() => setSidebarOpen(false)}
          className="fixed inset-0 z-20 bg-black/40 lg:hidden"
        />
      )}

      {/* Ana Alan */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Minimal Üst Çubuk */}
        <header className="flex items-center justify-between px-4 py-3 sm:px-6">
          <div className="flex items-center gap-2.5">
            {!sidebarOpen && (
              <button
                type="button"
                onClick={() => setSidebarOpen(true)}
                className="rounded-full p-2 text-slate-600 transition hover:bg-slate-100 dark:text-zinc-300 dark:hover:bg-zinc-800"
                title="Kenar çubuğunu aç"
              >
                <Menu className="h-5 w-5" />
              </button>
            )}
            <h1 className="text-base font-medium tracking-tight text-slate-800 dark:text-zinc-100">
              Demograph Cube
            </h1>
          </div>

          <button
            type="button"
            onClick={toggleTheme}
            title={isDark ? "Açık tema" : "Koyu tema"}
            className="rounded-full p-2 text-slate-600 transition hover:bg-slate-100 dark:text-zinc-300 dark:hover:bg-zinc-800"
          >
            {isDark ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
          </button>
        </header>

        {/* Sohbet Akışı */}
        <main className="flex-1 overflow-y-auto px-4 pb-8 pt-4 sm:px-6">
          <div className="mx-auto w-full max-w-5xl">
            {messages.length === 0 ? (
              <div className="flex min-h-[65vh] flex-col items-center justify-center py-6">
                <div
                  className="flex min-h-[120px] w-full max-w-3xl items-center justify-center overflow-hidden px-2 text-center"
                  onMouseEnter={() => setIsTickerPaused(true)}
                  onMouseLeave={() => setIsTickerPaused(false)}
                >
                  <button
                    key={rotatingIndex}
                    type="button"
                    onClick={() => sendPrompt(ROTATING_PROMPTS[rotatingIndex])}
                    title="Bu soruyu göndermek için tıklayın"
                    className="animate-prompt-slide-up gemini-gradient-text cursor-pointer text-balance text-center text-2xl font-semibold leading-snug tracking-tight transition-opacity hover:opacity-85 sm:text-3xl"
                  >
                    &ldquo;{ROTATING_PROMPTS[rotatingIndex]}&rdquo;
                  </button>
                </div>
              </div>
            ) : (
              <div className="space-y-8 pb-4">
                {messages.map((msg) => {
                  if (msg.role === "user") {
                    return (
                      <div key={msg.id} className="flex justify-end">
                        <div className="max-w-2xl rounded-3xl rounded-tr-md bg-[#e9eef6] px-5 py-3 text-sm leading-relaxed text-slate-900 dark:bg-[#282a2c] dark:text-zinc-100">
                          <p className="whitespace-pre-wrap">{msg.content}</p>
                        </div>
                      </div>
                    );
                  }

                  return (
                    <div key={msg.id} className="flex items-start gap-3 sm:gap-4">
                      <div className="gemini-sparkle-bg mt-1 flex h-8 w-8 shrink-0 items-center justify-center rounded-full text-white">
                        <Sparkles className="h-4 w-4" />
                      </div>

                      <div className="min-w-0 flex-1">
                        {msg.status === "loading" && (
                          <div className="inline-flex items-center gap-2.5 overflow-hidden rounded-2xl px-1 py-2 text-sm text-slate-500 dark:text-zinc-400">
                            <Loader2 className="h-4 w-4 shrink-0 animate-spin text-blue-500" />
                            <span
                              key={msg.statusText || "loading"}
                              className="animate-status-slide-down inline-block"
                            >
                              {msg.statusText || "Yanıt hazırlanıyor..."}
                            </span>
                          </div>
                        )}

                        {msg.status === "done" && msg.visualization && (
                          <DynamicDashboardRenderer
                            code={msg.visualization.code}
                            title={msg.visualization.title}
                            summary={msg.visualization.summary}
                            data={msg.rawData}
                          />
                        )}

                        {msg.status === "error" && (
                          <div className="flex items-center gap-2.5 rounded-2xl border border-rose-500/25 bg-rose-500/10 px-4 py-3 text-sm text-rose-700 dark:text-rose-200">
                            <AlertCircle className="h-4 w-4 shrink-0 text-rose-500" />
                            <span>{msg.error || "Bir hata oluştu."}</span>
                          </div>
                        )}
                      </div>
                    </div>
                  );
                })}
                <div ref={messagesEndRef} />
              </div>
            )}
          </div>
        </main>

        {/* Minimal Gemini Metin Kutusu */}
        <footer className="px-4 pb-5 pt-2 sm:px-6">
          <div className="mx-auto w-full max-w-3xl">
            <form
              onSubmit={handleSubmit}
              className="flex items-end gap-2 rounded-[28px] border border-slate-200/90 bg-[#f0f4f9] px-4 py-2.5 shadow-sm transition focus-within:border-blue-500/50 focus-within:bg-white focus-within:shadow-md dark:border-zinc-700/80 dark:bg-[#1e1f20] dark:focus-within:border-zinc-600 dark:focus-within:bg-[#232527]"
            >
              <textarea
                ref={textareaRef}
                rows={1}
                value={input}
                onChange={(e) => setInput(e.target.value)}
                onKeyDown={(e) => {
                  if (e.key === "Enter" && !e.shiftKey) {
                    e.preventDefault();
                    void handleSubmit();
                  }
                }}
                placeholder="Demograph Cube'a sorun..."
                className="max-h-44 flex-1 resize-none bg-transparent px-1 py-1.5 text-sm text-slate-900 placeholder-slate-500 outline-none dark:text-zinc-100 dark:placeholder-zinc-400"
              />

              <button
                type="submit"
                disabled={isSending || !input.trim()}
                aria-label="Gönder"
                className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-blue-600 text-white transition hover:bg-blue-700 disabled:cursor-not-allowed disabled:bg-slate-300 disabled:text-slate-500 dark:disabled:bg-zinc-700 dark:disabled:text-zinc-500"
              >
                {isSending ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <ArrowUp className="h-4 w-4" />
                )}
              </button>
            </form>
          </div>
        </footer>
      </div>
    </div>
  );
}
