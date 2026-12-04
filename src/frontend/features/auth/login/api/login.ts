type LoginRequest = { 
    email: string;
    password: string;
};

export async function login(request: LoginRequest): Promise<void> {
    const response = await fetch("/api/auth/login", {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
        },
        // include нужен, чтобы браузер мог принять cookie из login-ответа и прикрепить ее к последующим запросам
        credentials: "include",
        body: JSON.stringify(request),
    });

    if (!response.ok) {
        throw new Error("Login failed.");
    }
}