"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import type { FormEvent } from "react";
import { register } from "@/features/auth/register/api/register";

// Client Component нужен для useState и обработки submit формы.
// export тут используется для того, чтобы feature-компонент RegisterForm можно было импортировать в page.tsx.
export function RegisterForm() {
  // useRouter метод Next.js, который позволяет программно переходить на другой маршрут.
  const router = useRouter();

  // email и password — состояние controlled inputs.
  // React хранит актуальные значения полей и передаёт их в API-запрос.
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");

  // error хранит сообщение для пользователя.
  const [error, setError] = useState("");

  // isSubmitting показывает, что запрос регистрации ещё выполняется.
  // Это состояние блокирует повторную отправку формы.
  const [isSubmitting, setIsSubmitting] = useState(false);

  // event: FormEvent<HTMLFormElement> — тип события submit формы
  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    // Браузер по умолчанию перезагрузил бы страницу после submit.
    // Мы отменяем это поведение и отправляем запрос через API-функцию.
    event.preventDefault();

    setError("");
    setIsSubmitting(true);

    try {
      await register({
        email,
        password,
      });

      // После регистрации cookie еще не создана:
      // регистрация только создает пользователя.
      // Вход и установка Identity cookie выполняются на странице login.
      router.push(`/login`);
    } catch {
      // Backend использует generic error, поэтому frontend показывает
      // одинаковое сообщение для duplicate email, слабого пароля и сети.
      setError("Не удалось зарегистрироваться. Проверьте данные и попробуйте ещё раз.");
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <main className="flex min-h-screen items-center justify-center bg-slate-950 px-4 py-8">
      <section className="w-full max-w-md rounded-2xl bg-white p-8 shadow-2xl">
        <div className="mb-8">
          <p className="mb-3 text-sm font-semibold uppercase tracking-[0.2em] text-indigo-600">
            AuthService
          </p>

          <h1 className="text-3xl font-bold tracking-tight text-slate-950">
            Создать аккаунт
          </h1>

          <p className="mt-2 text-sm leading-6 text-slate-500">
            Зарегистрируйтесь, чтобы получить доступ к своему профилю.
          </p>
        </div>

        <form className="space-y-5" onSubmit={handleSubmit}>
          <label className="block">
            <span className="mb-2 block text-sm font-medium text-slate-700">
              Электронная почта
            </span>

            <input
              className="w-full rounded-xl border border-slate-200 bg-slate-50 px-4 py-3 text-slate-950 outline-none transition placeholder:text-slate-400 focus:border-indigo-500 focus:bg-white focus:ring-4 focus:ring-indigo-100"
              type="email"
              autoComplete="email"
              placeholder="you@example.com"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              required
            />
          </label>

          <label className="block">
            <span className="mb-2 block text-sm font-medium text-slate-700">
              Пароль
            </span>

            <input
              className="w-full rounded-xl border border-slate-200 bg-slate-50 px-4 py-3 text-slate-950 outline-none transition placeholder:text-slate-400 focus:border-indigo-500 focus:bg-white focus:ring-4 focus:ring-indigo-100"
              type="password"
              placeholder="Не менее 8 символов"
              autoComplete="new-password"
              minLength={8}
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              required
            />
            <span className="mt-2 block text-xs leading-5 text-slate-500">
              Нужны заглавная и строчная буквы, цифра и не буквенно-цифровой символ.
            </span>
          </label>

          {error && (
            <p
              className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700"
              role="alert"
            >
              {error}
            </p>
          )}

          <button
            className="w-full rounded-xl bg-indigo-600 px-4 py-3 font-semibold text-white shadow-lg shadow-indigo-200 transition hover:bg-indigo-700 focus:outline-none focus:ring-4 focus:ring-indigo-200 disabled:cursor-not-allowed disabled:opacity-60"
            type="submit"
            disabled={isSubmitting}
          >
            {isSubmitting ? "Создаём аккаунт..." : "Создать аккаунт"}
          </button>
        </form>

        <p className="mt-6 text-center text-sm text-slate-500">
          Уже есть аккаунт?{" "}
          <a
            className="font-semibold text-indigo-600 transition hover:text-indigo-700"
            href="/login"
          >
            Войти
          </a>
        </p>
      </section>
    </main>
  );
}
