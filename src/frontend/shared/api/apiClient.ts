import axios from "axios";

export const apiClient = axios.create({
  // Next.js rewrites this same-origin path to the backend.
  baseURL: "/api",
  timeout: 10_000,
  // Keep the session cookie behavior explicit for every auth request.
  withCredentials: true,
});
