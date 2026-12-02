import { getAuthToken } from "@/entities/auth/lib/tokenStorage";
import type { CurrentUser } from "@/entities/auth/model/types";

export async function getCurrentUser(): Promise<CurrentUser> {
    const token = getAuthToken();

    const response = await fetch("/api/auth/me", {
        headers: {
            Authorization: `Bearer ${token}`,
        },
    });

    if (!response.ok) {
        throw new Error("Failed to fetch current user.");
    }

    return response.json();
}
