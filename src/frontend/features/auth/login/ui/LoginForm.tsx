"use client";

import { useRouter } from "next/dist/client/components/navigation";
import { FormEvent, useState } from "react";
import { login } from "../api/login";

export function LoginForm() {
    const router = useRouter();

    const [email, setEmail] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState("");
    const [isSubmitting, setIsSubmitting] = useState(false);

    async function handleSubmit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault(); // нужен, чтобы браузер не перезагружал страницу после submit формы

        setError("");
        setIsSubmitting(true);

        try {
            await login({ email, password });
            router.push("/profile");
        } catch {
            setError("Не удалось войти. Проверьте email и пароль.");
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
                    С возвращением
                </h1>

                <p className="mt-2 text-sm leading-6 text-slate-500">
                    Войдите в аккаунт, чтобы открыть профиль.
                </p>
                </div>

                <form className="space-y-5" onSubmit={handleSubmit}>
                <label className="block">
                    <span className="mb-2 block text-sm font-medium text-slate-700">
                    Email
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
                    autoComplete="current-password"
                    placeholder="Введите пароль"
                    value={password}
                    onChange={(event) => setPassword(event.target.value)}
                    required
                    />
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
                    {isSubmitting ? "Входим..." : "Войти"}
                </button>
                </form>

                <p className="mt-6 text-center text-sm text-slate-500">
                Ещё нет аккаунта?{" "}
                <a
                    className="font-semibold text-indigo-600 transition hover:text-indigo-700"
                    href="/register"
                >
                    Создать аккаунт
                </a>
                </p>
            </section>
        </main>
    );
}