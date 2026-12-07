import type { RegisterResponse } from "@/entities/auth/model/types";
import { apiClient } from "@/shared/api/apiClient";

type RegisterRequest = {
  email: string;
  password: string;
};

export async function register(
  request: RegisterRequest,
): Promise<RegisterResponse> {
  const { data } = await apiClient.post<RegisterResponse>("/auth/register", request);
  return data;
}
