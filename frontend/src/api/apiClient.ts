import axios from "axios";

export const API_ORIGIN = "http://localhost:5243";
export const TOKEN_STORAGE_KEY = "intellidesk_token";
export const USER_STORAGE_KEY = "intellidesk_user";

const apiClient = axios.create({
  baseURL: `${API_ORIGIN}/api`,
  headers: {
    "Content-Type": "application/json",
  },
  timeout: 15000,
});

export function resolveAssetUrl(path?: string | null): string | null {
  if (!path) return null;
  if (path.startsWith("http://") || path.startsWith("https://")) return path;
  const base = apiClient.defaults.baseURL || API_ORIGIN;
  const origin = base.replace(/\/api\/?$/i, "");
  return `${origin}${path.startsWith("/") ? "" : "/"}${path}`;
}

apiClient.interceptors.request.use(
  (config) => {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => Promise.reject(error)
);

apiClient.interceptors.response.use(
  (response) => response,
  (error) => {
    const status = error?.response?.status;
    const requestUrl: string = error?.config?.url ?? "";
    if (status === 401 && !requestUrl.includes("/auth/login")) {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
      localStorage.removeItem(USER_STORAGE_KEY);
    }
    return Promise.reject(error);
  }
);

export default apiClient;
