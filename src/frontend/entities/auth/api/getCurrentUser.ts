import type { CurrentUser } from "@/entities/auth/model/types";

export async function getCurrentUser(): Promise<CurrentUser> {
    // credentials: "include" разрешает браузера автоматически
    // прикрепить HttpOnly (это защита от XSS (XSS - это атака через подделку запроса)) cookie Identity (это аутентификационный cookie)
    // к cross-origin/fetch-запросу (cross-origin это запрос к другому домену).
    // JavaScript не читает cookie и не хранит authentication credentials (credentials это аутентификационные учетные данные) вручную.
    const response = await fetch("/api/auth/me", {
        credentials: "include",
    });

    if (!response.ok) {
        throw new Error("Failed to fetch current user.");
    }

    return response.json();
}
