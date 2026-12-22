import axios, { type InternalAxiosRequestConfig } from "axios";

import { decodeJwtPart } from "../lib/jwt";

const apiConfig = {
  // Next.js проксирует запросы с этого же origin на backend.
  baseURL: "/api",
  timeout: 10_000,
  withCredentials: true,
};

// axios.create возвращает новый Axios экземпляр каждрый раз.
// оба начинают с одинакого url и timeout, но у каждщого есть свой interceptor (перехватчика)
export const apiClient = axios.create(apiConfig); // отправляет стандартные запросы, такие как вход в систему, регистрация, cookie-mode profile и /refresh
export const authApiClient = axios.create(apiConfig); // отправляет JWT защищенный запрос. Он добавляет Authorization: Bearer и может refresh и повторный запрос после 401

// AccessTokenResponse описывает тело ответа API при JWT-входе и при refresh.
// Пример: { accessToken: "eyJhbGciOiJIUzI1NiJ9.eyJyb2xlIjoiVXNlciJ9.signature", expiresAt: "2026-12-22T10:15:00Z" }.
export type AccessTokenResponse = {
  accessToken: string;
  expiresAt: string;
};

// AccessSessionInput используется при установке сессии из ответа API.
// Пересечение & объединяет поля ответа с полем source, которое добавляет фронтенд.
// Пример: { accessToken: "…", expiresAt: "…", source: "login" }.
// При обновлении токена через refresh используется source: "refresh".
type AccessSessionInput = AccessTokenResponse & { source: "login" | "refresh" };

// SessionUser хранит роли из текущего access-токена.
// Примеры: { roles: ["User"] } и { roles: ["User", "Admin"] }.
export type SessionUser = {
  roles: string[];
};

// JwtAccessSession — готовая сессия в памяти вкладки, которую возвращает getAccessSession().
// Пример: { accessToken: "…", expiresAt: "…", source: "login", user: { roles: ["User"] } }.
export type JwtAccessSession = AccessSessionInput & { user: SessionUser };

function createAccessSession(session: AccessSessionInput): JwtAccessSession {
  // split(".") делит JWT на [заголовок, payload, подпись]. Индекс [1] берёт вторую часть.
  // Например, для eyJhbGciOiJIUzI1NiJ9.eyJyb2xlIjoiVXNlciJ9.signature это "eyJyb2xlIjoiVXNlciJ9".
  // После декодирования получаем объект { role: "User" }.
  const payload = typeof session.accessToken === "string" ? session.accessToken.split(".")[1] : undefined;

  // { role } — деструктуризация. Она берёт одноимённое поле объекта в переменную role.
  // Для { role: "User" } это то же самое, что const role = decodedPayload.role.
  const { role } = decodeJwtPart(payload);

  // [role] создаёт массив из одного элемента: "User" превращается в ["User"].
  // Array.isArray(role) проверяет, является ли claim массивом.
  // Если да, filter оставляет только строки: ["User", 42, "Admin"] превращается в ["User", "Admin"].
  // Если claim отсутствует или имеет другой тип, например 42, получаем [].
  const roles = typeof role === "string"
    ? [role]
    : Array.isArray(role) ? role.filter((value) => typeof value === "string") : [];

  // ...session копирует поля исходного объекта в новый. Затем добавляется поле user.
  // Например, { accessToken: "…", expiresAt: "…", source: "refresh" }
  // становится { accessToken: "…", expiresAt: "…", source: "refresh", user: { roles: ["Admin"] } }.
  return { ...session, user: { roles } };
}

// AuthRequestConfig - добавляет функции учета к запрос Axios
// InternalAxiosRequestConfig это Axios конфигурация запроса.
// Он содержит вещи такие как URL, метод и header.
// Также мы добавляем два оптиональных поля для нашего interceptors (перехватчика)
type AuthRequestConfig = InternalAxiosRequestConfig & {
  // фиксирует, к какому сеансу входа относится запрос.
  // Старый запрос пользователя А ни в коем случае не должен повторяться с использованием токена пользователя В
  // после нового входа в систему
  authSessionVersion?: number;
  // фиксирует, была ли попытка отправки этого запроса повторена после получения ошибки 401
  // Это предотваращает возникновение цикла повторных попыток
  authRetried?: boolean;
};

// Access живёт только в памяти вкладки. Refresh-cookie добавляет сам браузер.
let accessSession: JwtAccessSession | null = null; // Текущий access JWT, спрк лейсивия и от куда пришел
// Асинхронная операция выполняющая получение нового токена доступа, если такая операция запущена
// Первый запрос начинает refresh и хранит promice. Если двва или больше запрос нужен refresh пока HTTP делает запрос
// Оба получют одинаковый promise.
// То есть все три ожидают одного и того же результата. Это называется "однопотоквым выполнением"
let refreshInFlight: Promise<string> | null = null;
let sessionVersion = 0;
let sessionEnded = false;
// Set — набор уникальных значений. new Set() создаёт пустой набор.
// <() => void> задаёт тип его элементов: функции без аргументов, чей результат не используется.
// Например, если дважды добавить одну и ту же функцию onSessionChanged, в наборе она будет один раз.
// Здесь храним функции, которые нужно вызвать, когда изменится сессия.
const accessSessionListeners = new Set<() => void>();

// Файл cookie обновления хранится в хранилище файлов cookie браузера.
// Когда сервер отправляет запрос Set-Cookie, браузер сохраняет его.
// При вызове JavaScript функции /api/auth/jwt/refresh браузер проверяет путь
// и другие атрибуты файлы cookie и автоматически просоединяет его.
// Аттрибует HttpOnly не позволяет нашему JavaScript считывать значение файла cookie.
// При этом браузер по-прежнему может отправлять его

export function getAccessSession(): JwtAccessSession | null {
  return accessSession;
}

// listener: () => void — функция, которую передаём для подписки.
// Второе () => void — тип возвращаемой функции. Её вызывают, чтобы отписаться.
// Пример подписки и отписки:
// const unsubscribe = subscribeToAccessSession(() => console.log(getAccessSession()?.user.roles));
// unsubscribe();
export function subscribeToAccessSession(listener: () => void): () => void {
  accessSessionListeners.add(listener);
  // Возвращаемая стрелочная функция запоминает этот listener.
  // delete выполнится при вызове unsubscribe() и удалит из набора именно его.
  return () => accessSessionListeners.delete(listener);
}

// После изменения сессии forEach перебирает подписчиков, а listener() вызывает каждого.
// Например, после refresh React узнаёт об изменении, читает сессию через getAccessSession(),
// и RoleGate проверяет роли из нового токена.
function notifyAccessSessionChanged(): void {
  accessSessionListeners.forEach((listener) => listener());
}

// Promise<void> позволяет дождаться завершения восстановления. Сессию затем читаем отдельно.
// && требует выполнения обоих условий, а !sessionEnded означает sessionEnded === false.
// Например, после перезагрузки вкладки accessSession === null. Если сессия ещё не завершена,
// ждём refreshAccessToken(): браузер отправит refresh-cookie, если она есть.
// При успехе сессия сохранится в памяти, а при ошибке Promise завершится с ошибкой.
// Если access-токен уже в памяти или пользователь вышел, запрос refresh пропускается.
export async function restoreAccessSession(): Promise<void> {
  if (accessSession === null && !sessionEnded) {
    await refreshAccessToken();
  }
}

export function setAccessSession(session: AccessSessionInput | null): void {
  accessSession = session === null ? null : createAccessSession(session);
  sessionEnded = session === null;
  sessionVersion++;
  refreshInFlight = null;
  notifyAccessSessionChanged();
}

function refreshAccessToken(): Promise<string> {
  if (sessionEnded) {
    return Promise.reject(new Error("JWT-сессия завершена."));
  }

  // Single-flight: пока refresh в работе, все запросы ждут один и тот же Promise.
  if (refreshInFlight !== null) {
    return refreshInFlight;
  }

  const version = sessionVersion;
  // Публичный клиент без перехватчиков JWT: 401 самого refresh не запускает новый refresh.
  refreshInFlight = apiClient.post<AccessTokenResponse>("/auth/jwt/refresh")
    // .then обрабатывает положительный ответ (ответ AccessTokenResponse)
    // можно использовать другую запись .then(response => { const data = response.data; ... })
    .then(({ data }) => { 
      // Приложение может выйти зи системы или снова вошло в нее во время ожидания ответа от сервера
      if (version !== sessionVersion) {
        throw new Error("Сессия сменилась во время обновления.");
      }

      // data.accessToken означает прочти accessToken, если data существует, иначе верни не найдено
      // !"" - true      !"token" - false
      if (typeof data?.accessToken !== "string" || !data.accessToken) {
        throw new Error("Сервер не вернул access-токен.");
      }

      // ...data - копирует поля из ответа в новый объект
      accessSession = createAccessSession({ ...data, source: "refresh" });
      notifyAccessSessionChanged();
      return data.accessToken;
    })
    .catch((error: unknown) => {
      // Ответ от прежней сессии не должен разлогинить пользователя после нового входа.
      if (version === sessionVersion) {
        setAccessSession(null);
      }

      throw error;
    })
    // В случае успеха версия сеанса остаётся неизменной, поэтому `refreshInFlight` принимает значение `null`,
    // и при необходимости в последующем запросе можно запустить новое обновление.
    // В случае сбоя для текущего сеанса функция `setAccessSession(null)` уже очистила ссылку.
    // Если запущен новый сеанс, проверка версии предотвращает очистку обещания этого нового сеанса старой операцией.
    .finally(() => {
      if (version === sessionVersion) {
        refreshInFlight = null;
      }
    });

  return refreshInFlight;
}

async function refreshForProtectedRequest(): Promise<string> {
  const version = sessionVersion;
  try {
    return await refreshAccessToken();
  } catch (error) {
    // Перенаправляем только после сбоя, завершившего именно эту сессию.
    if (sessionEnded && sessionVersion === version + 1 && window.location.pathname !== "/login") {
      window.location.replace("/login");
    }
    throw error;
  }
}

// Перехватчик запросов запускается перед отправкой
authApiClient.interceptors.request.use(async (config: AuthRequestConfig) => {
  // Если значение authSessionVersion, то будет использоваться sessionVersion
  const version = config.authSessionVersion ?? sessionVersion;
  config.authSessionVersion = version;

  // После hard reload память пуста. Первый защищённый запрос ждёт тихого восстановления.
  // Если память пуста по поводу accessToken, то делает hard reload. ЖДем refreh перед отправкой защищенный запрос
  const token = accessSession?.accessToken ?? await refreshForProtectedRequest();
  if (version !== sessionVersion) {
    throw new Error("Сессия сменилась до отправки запроса.");
  }

  config.headers.set("Authorization", `Bearer ${token}`);
  return config;
});

// Перехватчик ответов обрабатывает код 401 и выполняет повторную попытку один раз
// Axios позволяет указать два обратных вызова: один для успешного выполнения, другой — для отказа.
// Значение `undefined` означает, что успешные ответы остаются без изменений.
// Второй обратный вызов обрабатывает ошибки.
authApiClient.interceptors.response.use(undefined, async (error: unknown) => {
  if (!axios.isAxiosError(error) || error.response?.status !== 401 || !error.config) {
    throw error;
  }

  const config: AuthRequestConfig = error.config;
  if (config.authRetried || config.authSessionVersion !== sessionVersion || sessionEnded) {
    throw error;
  }

  config.authRetried = true;
  // Запоздалый 401 может прийти уже после refresh. Если токен сменился, повторяем
  // запрос с актуальным access и не ротируем refresh ещё раз.
  if (accessSession === null ||
      config.headers.get("Authorization") === `Bearer ${accessSession.accessToken}`) {
    await refreshForProtectedRequest();
  }

  return authApiClient.request(config);
});
