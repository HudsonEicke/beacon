import axios from 'axios';
import type { AppStore } from '@/store/store';
import { setAccessToken, clearTokens } from '@/store/authSlice';
import type { AuthResponse } from '@/types';
import { isTokenExpiring } from '@/lib/jwt';

const TOKEN_REFRESH_MARGIN_MS = 30_000;

const REFRESH_LOCK_NAME = 'beacon-refresh';

// withCredentials sends the refresh cookie to the API on another port in development;
// the header is the API's CSRF check, since another site's page can't add it without passing CORS
const api = axios.create({
    baseURL: import.meta.env.VITE_API_URL,
    withCredentials: true,
    headers: { 'X-Requested-With': 'XMLHttpRequest' }
});

// passed in rather than imported, so the store can import the services without a circular import, and tests can use their own store
let store: AppStore;

export const injectStore = (appStore: AppStore) => {
    store = appStore;
};

api.interceptors.request.use((config) => {
    const token = store.getState().auth.accessToken;

    if (token)
    {
        config.headers.Authorization = `Bearer ${token}`;
    }

    return config;
});

let refreshPromise: Promise<string> | null = null;

const postRefresh = async (): Promise<string> =>
{
    const { data } = await api.post<AuthResponse>('/auth/refresh');
    store.dispatch(setAccessToken(data.accessToken));

    return data.accessToken;
};

// tabs share the refresh cookie, and the server rotates it on every refresh, so tabs take turns: a second tab that sent the
// same cookie would look like a stolen token and end every session. Requests within one tab share a single refresh.
export function refreshAccessToken(): Promise<string>
{
    if (!refreshPromise)
    {
        const refresh = navigator.locks
            ? navigator.locks.request(REFRESH_LOCK_NAME, postRefresh)
            : postRefresh();

        refreshPromise = refresh.finally(() => {
            refreshPromise = null;
        });
    }

    return refreshPromise;
}

// for the SignalR hub, which can't use the axios retry-on-401
export async function getFreshAccessToken(): Promise<string>
{
    const { accessToken } = store.getState().auth;

    if (accessToken && !isTokenExpiring(accessToken, TOKEN_REFRESH_MARGIN_MS))
    {
        return accessToken;
    }

    try
    {
        return await refreshAccessToken();
    }
    catch (error)
    {
        // only a refused refresh ends the session; a network error is left for the hub's next retry
        if (axios.isAxiosError(error) && error.response?.status === 401)
        {
            store.dispatch(clearTokens());
        }

        throw error;
    }
}

api.interceptors.response.use(
    (response) => response,
    async (error) => {
        const originalRequest = error.config;
        const isAuthEndpoint = originalRequest.url?.startsWith('/auth/');

        if(error.response?.status === 401 && !originalRequest._retry && !isAuthEndpoint)
        {
            originalRequest._retry = true;

            try
            {
                const currentToken = store.getState().auth.accessToken;
                const sentWithCurrentToken = originalRequest.headers.Authorization === `Bearer ${currentToken}`;

                const accessToken = currentToken && !sentWithCurrentToken
                    ? currentToken
                    : await refreshAccessToken();

                originalRequest.headers.Authorization = `Bearer ${accessToken}`;
                return api(originalRequest);
            }
            catch
            {
                store.dispatch(clearTokens());
                return Promise.reject(error);
            }
        }

        return Promise.reject(error);
});

export default api;
