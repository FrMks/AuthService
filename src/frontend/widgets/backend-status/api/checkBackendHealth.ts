import { apiClient } from "@/shared/api/apiClient";

export async function checkBackendHealth(signal: AbortSignal): Promise<void> {
    await apiClient.get("/health", { signal });
}
