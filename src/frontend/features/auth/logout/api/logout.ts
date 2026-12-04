export async function logout(): Promise<void> {
  const response = await fetch("/api/auth/logout", {
    method: "POST",
    // указывает браузеру отправлять и принимать учетные данные даже при кросс-доменных запросах
    // (когда адерс запроса отличается от текущего домена страницы)
    // "include" нужен, чтобы браузер отправил текущую HttpOnly cookie с logout-запросом
    credentials: "include",
  });

  if (!response.ok)
  {
    throw new Error("Logout failed.");
  }
}
