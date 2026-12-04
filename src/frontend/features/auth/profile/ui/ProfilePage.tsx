"use client";

import { getCurrentUser } from "@/entities/auth/api/getCurrentUser";
import type { CurrentUser } from "@/entities/auth/model/types";
import { logout } from "@/features/auth/logout/api/logout";
import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";

export function ProfilePage() {
  const router = useRouter();

  const [user, setUser] = useState<CurrentUser | null>(null);
  const [error, setError] = useState("");
  const [isLoading, setIsLoading] = useState(true);
  const [isLoggingOut, setIsLoggingOut] = useState(false);

  useEffect(() => {
    async function loadUser() {
      try {
        const currentUser = await getCurrentUser();
        setUser(currentUser);
      } catch {
        router.replace("/login");
      } finally {
        setIsLoading(false);
      }
    }

    loadUser();
  }, [router]);

  async function handleLogout() {
    setError("");
    setIsLoggingOut(true);

    try {
      // Вызываем backend, чтобы завершить Identity-сессию и удалить cookie браузера.
      await logout();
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
      <section className="w-full max-w-lg rounded-2xl bg-white p-8 shadow-2xl sm:p-10">
        <div className="mb-8">
          <p className="mb-3 text-sm font-semibold uppercase tracking-[0.2em] text-indigo-600">
            AuthService
          </p>

          <h1 className="text-3xl font-bold tracking-tight text-slate-950">
            Мой профиль
          </h1>

          <p className="mt-2 text-sm leading-6 text-slate-500">
            Данные загружены из защищённой сессии.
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
        </dl>

        {error && (
          <p
            className="mt-5 rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700"
            role="alert"
          >
            {error}
          </p>
        )}

        <button
          className="mt-6 w-full rounded-xl border border-slate-300 px-4 py-3 font-semibold text-slate-700 transition hover:border-red-300 hover:bg-red-50 hover:text-red-700 focus:outline-none focus:ring-4 focus:ring-red-100 disabled:cursor-not-allowed disabled:opacity-60"
          type="button"
          onClick={handleLogout}
          disabled={isLoggingOut}
        >
          {isLoggingOut ? "Выходим…" : "Выйти из аккаунта"}
        </button>
      </section>
    </main>
  );
}
