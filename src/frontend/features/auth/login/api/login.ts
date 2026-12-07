import { apiClient } from "@/shared/api/apiClient";

type LoginRequest = {
  email: string;
  password: string;
};

export async function login(request: LoginRequest): Promise<void> {
  await apiClient.post("/auth/login", request);
}
