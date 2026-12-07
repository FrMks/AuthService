import type { RegisterResponse } from "@/entities/auth/model/types";

type RegisterRequest = {
  email: string;
  password: string;
};

// API-функция feature отвечает только за HTTP-вызов регистрации.
// UI-компонент не должен знать детали URL, HTTP-метода и JSON-запроса.
// export тут используется для того, чтобы feature-компонент RegisterForm можно было импортировать в api/register.ts.
// Promise<RegisterResponse> — тип возвращаемого значения функции register.
// Он описывает, что функция возвращает Promise, который разрешается в объект типа RegisterResponse.
// Promise - то есть асинхронная операция, которая может завершиться успешно с результатом типа RegisterResponse или завершиться с ошибкой.
export async function register(
  request: RegisterRequest,
): Promise<RegisterResponse> {
  // /api/auth/register — публичный frontend-адрес.
  // Next.js rewrite перенаправляет его на backend endpoint /auth/register.
  const response = await fetch("/api/auth/register", {
    method: "POST",
    headers: {
      // Сообщаем backend, что тело запроса содержит JSON.
      "Content-Type": "application/json",
    },
    // Разрешаем браузеру автоматически отправлять cookie вместе с auth-запросом.
    credentials: "include",
    // JSON.stringify сериализует JavaScript-объект в JSON-строку.
    body: JSON.stringify(request),
  });

  if (!response.ok) {
    throw new Error("Registration failed.");
  }

  // response.json десериализует JSON-ответ в JavaScript-объект.
  return response.json();
}
