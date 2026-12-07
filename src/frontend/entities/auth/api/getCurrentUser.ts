import type { CurrentUser } from "@/entities/auth/model/types";
import { apiClient } from "@/shared/api/apiClient";

export async function getCurrentUser(): Promise<CurrentUser> {
  const { data } = await apiClient.get<CurrentUser>("/auth/me");
  return data;
}
