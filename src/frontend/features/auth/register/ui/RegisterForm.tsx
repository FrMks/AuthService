"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import type { FormEvent } from "react";
import { register } from "@/features/auth/register/api/register";

// Client Component нужен для useState, обработки submit и sessionStorage.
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
      const data = await register({
        email,
        password,
      });

      // sessionStorage хранит token только в текущей вкладке браузера.
      // authToken — ключ, по которому остальные frontend-функции найдут
      // token и добавят его в Authorization: Bearer <token>.
      // мы храним token чтобы после регистрации пользователь оставался авторизованным.
      sessionStorage.setItem("authToken", data.token);

      // После регистрации переходим на страницу профиля.
      router.push("/profile");
    } catch {
      // Backend использует generic error, поэтому frontend показывает
      // одинаковое сообщение для duplicate email, слабого пароля и сети.
      setError("Registration failed.");
    } finally {
      setIsSubmitting(false);
    }
  }

  return (
    <main>
      <h1>Register</h1>

      <form onSubmit={handleSubmit}>
        <label>
          Email
          <input
            type="email"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            required
          />
        </label>

        <label>
          Password
          <input
            type="password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            required
          />
        </label>

        {error && <p>{error}</p>}

        <button type="submit" disabled={isSubmitting}>
          {isSubmitting ? "Registering..." : "Register"}
        </button>
      </form>
    </main>
  );
}
