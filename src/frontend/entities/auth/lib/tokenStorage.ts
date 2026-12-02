const AUTH_TOKEN_KEY = "authToken";

export function setAuthToken(token: string): void {
    sessionStorage.setItem(AUTH_TOKEN_KEY, token);
}

export function getAuthToken(): string | null {
    return sessionStorage.getItem(AUTH_TOKEN_KEY);
}

export function removeAuthToken(): void {
    sessionStorage.removeItem(AUTH_TOKEN_KEY);
}
