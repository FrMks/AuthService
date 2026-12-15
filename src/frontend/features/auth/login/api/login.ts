import type { AuthMode } from "@/entities/auth/model/types";
import { apiClient, setAccessSession, type AccessTokenResponse } from "@/shared/api/apiClient";

type LoginRequest = {
  email: string;
  password: string;
};

export async function login(request: LoginRequest, mode: AuthMode): Promise<void> {
  if (mode === "cookie") {
    await apiClient.post("/auth/login", request);
    return;
  }

  const { data } = await apiClient.post<AccessTokenResponse>("/auth/login", request, {
    params: { useJwt: true },
  });
  setAccessSession({ ...data, source: "login" });
}
