import api from "./api";
import type { LoginRequest, RegisterRequest, AuthResponse } from "@/types";

export const login = async(request: LoginRequest): Promise<AuthResponse> => {
    const { data } = await api.post<AuthResponse>('/auth/login', request);
    return data;
};

export const register = async(request: RegisterRequest): Promise<AuthResponse> => {
    const { data } = await api.post<AuthResponse>('/auth/register', request);
    return data;
};

// the refresh token goes in the HttpOnly cookie, so there's no body to send
export const logout = async(): Promise<AuthResponse> => {
    const { data } = await api.post<AuthResponse>('/auth/logout');
    return data;
};
