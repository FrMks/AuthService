"use client";

import { getCurrentUser } from "@/entities/auth/api/getCurrentUser";
import type { AuthMode, CurrentUser } from "@/entities/auth/model/types";
import { logout } from "@/features/auth/logout/api/logout";
import { getAccessSession, type JwtAccessSession } from "@/shared/api/apiClient";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { JwtSessionDetails } from "./JwtSessionDetails";

export function ProfilePage({ mode }: { mode: AuthMode }) {
  const router = useRouter();

  const [user, setUser] = useState<CurrentUser | null>(null);
  const [session, setSession] = useState<JwtAccessSession | null>(null);
  const [error, setError] = useState("");
  const [isLoading, setIsLoading] = useState(true);
  const [isLoggingOut, setIsLoggingOut] = useState(false);

  useEffect(() => {
    async function loadUser() {
      try {
        const currentUser = await getCurrentUser(mode);
        setUser(currentUser);
        setSession(mode === "jwt" ? getAccessSession() : null);
      } catch {
        router.replace("/login");
      } finally {
        setIsLoading(false);
      }
    }

    loadUser();
  }, [mode, router]);

  async function handleLogout() {
    setError("");
    setIsLoggingOut(true);

    try {
      await logout(mode);
      router.replace("/login");
    } catch {
      setError("Не удалось выйти. Попробуйте ещё раз.");
      setIsLoggingOut(false);
    }
  }

  if (isLoading) {
    return (
      <main className="flex min-h-screen items-center justify-center bg-slate-950 px-4 py-8">
        <p className="text-sm font-medium text-slate-300">Загружаем профиль…</p>
      </main>
    );
  }

  if (user === null) {
    return null;
  }

  return (
    <main className="flex min-h-screen items-center justify-center bg-slate-950 px-4 py-8">
      <section className="w-full max-w-3xl rounded-2xl bg-white p-6 shadow-2xl sm:p-10">
        <div className="mb-8">
          <p className="mb-3 text-sm font-semibold uppercase tracking-[0.2em] text-indigo-600">
            AuthService
          </p>

          <h1 className="text-3xl font-bold tracking-tight text-slate-950">
            Мой профиль
          </h1>

          <p className="mt-2 text-sm leading-6 text-slate-500">
            Способ входа — {mode === "jwt" ? "JWT Bearer" : "Identity-cookie"}.
          </p>
        </div>

        <dl className="space-y-4 rounded-xl border border-slate-200 bg-slate-50 p-5">
          <div>
            <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500">
              Идентификатор
            </dt>
            <dd className="mt-1 break-all text-sm font-medium text-slate-900">
              {user.id}
            </dd>
          </div>

          <div>
            <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500">
              Электронная почта
            </dt>
            <dd className="mt-1 break-all text-sm font-medium text-slate-900">
              {user.email}
            </dd>
          </div>

          <div>
            <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500">
              Роли
            </dt>
            <dd className="mt-1 text-sm font-medium text-slate-900">
              {user.roles?.join(", ") || "Нет назначенных ролей"}
            </dd>
          </div>
        </dl>

        <div className="mt-6 space-y-6">
          {mode === "jwt" && session && <JwtSessionDetails session={session} />}
          <section aria-labelledby="cookie-heading" className="rounded-xl border border-slate-200 bg-slate-50 p-4">
            <h2 id="cookie-heading" className="font-bold text-slate-950">
              {mode === "jwt" ? "Refresh-cookie" : "Identity-cookie"}
            </h2>
            <p className="mt-2 text-sm text-slate-600">
              {mode === "jwt"
                ? "Сервер выдаёт refresh_token в Set-Cookie. Браузер отправляет её на /api/auth/jwt/refresh, чтобы получить новый access. Срок refresh-сессии не приходит в JSON."
                : "POST /auth/login подтверждает вход статусом 200 и выдаёт Identity-cookie в Set-Cookie. Тело ответа пустое. Браузер отправляет cookie на /api/auth/me, а сервер возвращает идентификатор, email и роли."}
            </p>
            <p className="mt-2 text-sm text-slate-600">
              Cookie имеет флаг HttpOnly. Её атрибуты, включая Expires, можно посмотреть в DevTools,
              на вкладке Network в ответе на вход или обновление.
            </p>
          </section>
        </div>

        {error && (
          <p
            className="mt-5 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700"
            role="alert"
          >
            {error}
          </p>
        )}

        <div className="mt-6 flex flex-wrap items-center gap-4">
          <button
            className="rounded-xl border border-slate-300 px-4 py-3 font-semibold text-slate-700 transition hover:border-red-300 hover:bg-red-50 hover:text-red-700 focus:outline-none focus:ring-4 focus:ring-red-100 disabled:cursor-not-allowed disabled:opacity-60"
            type="button"
            onClick={handleLogout}
            disabled={isLoggingOut}
          >
            {isLoggingOut ? "Выходим…" : "Выйти из аккаунта"}
          </button>
          <Link href="/login" className="font-semibold text-indigo-600 hover:underline">
            Выбрать другой способ входа
          </Link>
        </div>
      </section>
    </main>
  );
}
