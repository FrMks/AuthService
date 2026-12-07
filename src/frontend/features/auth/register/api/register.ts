import type { RegisterResponse } from "@/entities/auth/model/types";
import { apiClient } from "@/shared/api/apiClient";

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
  const { data } = await apiClient.post<RegisterResponse>("/auth/register", request);
  return data;
}
