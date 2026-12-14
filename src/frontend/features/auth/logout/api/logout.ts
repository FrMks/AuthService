import type { AuthMode } from "@/entities/auth/model/types";
import { apiClient, authApiClient, setAccessSession } from "@/shared/api/apiClient";

export async function logout(mode: AuthMode): Promise<void> {
  if (mode === "cookie") {
    await apiClient.post("/auth/logout");
    return;
  }

  await authApiClient.post("/auth/jwt/logout");
  setAccessSession(null);
}
