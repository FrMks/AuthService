"use client";

import { useEffect, useState } from "react";
import type { JwtAccessSession } from "@/shared/api/apiClient";

function decodeJwtPart(part: string | undefined): Record<string, unknown> {
  if (!part) return {};

  try {
    // JWT использует Base64URL. Сначала восстанавливаем обычный Base64,
    // затем декодируем UTF-8. Читаем поля для UI, подпись проверяет сервер.
    const base64 = part.replace(/-/g, "+").replace(/_/g, "/");
    const bytes = Uint8Array.from(atob(base64), (character) => character.charCodeAt(0));
    const value: unknown = JSON.parse(new TextDecoder().decode(bytes));
    return value !== null && typeof value === "object" && !Array.isArray(value)
      ? value as Record<string, unknown>
      : {};
  } catch {
    return {};
  }
}

function formatDate(timestamp: number): string {
  return Number.isFinite(timestamp)
    ? new Date(timestamp).toLocaleString("ru-RU", {
        year: "numeric", month: "2-digit", day: "2-digit",
        hour: "2-digit", minute: "2-digit", second: "2-digit", timeZoneName: "short",
      })
    : "Сервер не передал";
}

function formatJwtDate(value: unknown): string {
  // iat, nbf и exp в JWT содержат секунды, а JavaScript Date ждёт миллисекунды.
  return formatDate(typeof value === "number" ? value * 1000 : NaN);
}

function formatClaim(value: unknown): string {
  if (typeof value === "string") return value;
  if (Array.isArray(value)) return value.filter((item) => typeof item === "string").join(", ") || "—";
  return "—";
}

export function JwtSessionDetails({ session }: { session: JwtAccessSession }) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    const intervalId = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(intervalId);
  }, []);

  const [encodedHeader, encodedPayload] = session.accessToken.split(".");
  const header = decodeJwtPart(encodedHeader);
  const payload = decodeJwtPart(encodedPayload);
  const apiExpiry = Date.parse(session.expiresAt);
  const remaining = Math.max(0, Math.ceil((apiExpiry - now) / 1000));
  const countdown = !Number.isFinite(remaining)
    ? "Нет данных"
    : remaining === 0
      ? "Срок истёк"
      : `${Math.floor(remaining / 60)} мин ${remaining % 60} сек`;
  const lifetime = typeof payload.iat === "number" && typeof payload.exp === "number"
    ? `${payload.exp - payload.iat} сек`
    : "Нет данных";
  const rows = [
    ["Получен из", session.source === "login"
      ? "POST /auth/login?useJwt=true"
      : "POST /auth/jwt/refresh"],
    ["Ответ API · expiresAt", formatDate(apiExpiry)],
    ["Выдан · iat", formatJwtDate(payload.iat)],
    ["Действителен с · nbf", formatJwtDate(payload.nbf)],
    ["Истекает · exp", formatJwtDate(payload.exp)],
    ["Срок действия · exp − iat", lifetime],
    ["До истечения", countdown],
    ["Алгоритм подписи · alg", formatClaim(header.alg)],
    ["Тип токена · typ", formatClaim(header.typ)],
    ["Издатель · iss", formatClaim(payload.iss)],
    ["Получатели · aud", formatClaim(payload.aud)],
    ["Пользователь · sub", formatClaim(payload.sub)],
    ["Цепочка входа · sid", formatClaim(payload.sid)],
    ["Идентификатор JWT · jti", formatClaim(payload.jti)],
  ];

  return (
    <section aria-labelledby="access-token-heading" className="space-y-4">
      <div>
        <h2 id="access-token-heading" className="text-xl font-bold text-slate-950">Access JWT</h2>
        <p className="mt-1 text-sm text-slate-600">
          Время показано в часовом поясе браузера. JWT хранится в памяти вкладки и передаётся в заголовке
          {" "}<code>Authorization: Bearer …</code>.
        </p>
        <p className="mt-1 text-sm text-slate-600">
          После обновления <code>iat</code> показывает время выдачи нового access. Идентификатор входа <code>sid</code> сохраняется.
        </p>
      </div>
      <dl className="grid gap-px overflow-hidden rounded-xl border border-slate-200 bg-slate-200 sm:grid-cols-2">
        {rows.map(([label, value]) => (
          <div key={label} className="bg-white px-4 py-3">
            <dt className="text-sm font-medium text-slate-600">{label}</dt>
            <dd className="mt-1 break-words font-mono text-sm text-slate-950">{value}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}
