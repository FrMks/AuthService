import type { AuthMode, CurrentUser } from "@/entities/auth/model/types";
import { apiClient, authApiClient } from "@/shared/api/apiClient";

export async function getCurrentUser(mode: AuthMode): Promise<CurrentUser> {
  const { data } = mode === "jwt"
    // В браузере обе сессии могут существовать одновременно. Fetch с omit
    // отправляет только Bearer, чтобы Identity-cookie не скрыла истечение JWT.
    ? await authApiClient.get<CurrentUser>("/auth/me", { adapter: "fetch", withCredentials: false })
    : await apiClient.get<CurrentUser>("/auth/me");
  return data;
}
