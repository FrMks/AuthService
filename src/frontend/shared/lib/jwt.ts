export function decodeJwtPart(part: string | undefined): Record<string, unknown> {
  if (!part) return {};

  try {
    // JWT использует Base64URL. Сначала восстанавливаем обычный Base64,
    // затем декодируем UTF-8. Читаем поля для UI, подпись проверяет сервер.
    const base64 = part.replace(/-/g, "+").replace(/_/g, "/");
    const bytes = Uint8Array.from(atob(base64), (character) => character.charCodeAt(0));
    const value: unknown = JSON.parse(new TextDecoder().decode(bytes));
    return value !== null && typeof value === "object" && !Array.isArray(value)
      ? value as Record<string, unknown>
      : {};
  } catch {
    return {};
  }
}
