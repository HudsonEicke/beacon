import { createSlice, createAsyncThunk } from '@reduxjs/toolkit';
import type { PayloadAction } from '@reduxjs/toolkit';
import { isAxiosError } from 'axios';
import { login as loginRequest, register as registerRequest, logout as logoutRequest } from '@/services/authService';
import { refreshAccessToken } from '@/services/api';
import { getApiError } from '@/lib/utils';
import type { LoginRequest, RegisterRequest } from '@/types';

export type SessionStatus = 'checking' | 'authenticated' | 'anonymous';

interface AuthState
{
    accessToken: string | null;
    session: SessionStatus;
    status: 'idle' | 'loading' | 'succeeded' | 'failed';
    error: string | null;
}

const initialState: AuthState = {
    accessToken: null,
    session: 'checking',
    status: 'idle',
    error: null
};

export const login = createAsyncThunk<
    string,
    LoginRequest,
    { rejectValue: string }
>('auth/login', async (request, { rejectWithValue }) => {
    try
    {
        const { accessToken } = await loginRequest(request);
        return accessToken;
    }
    catch (err)
    {
        return rejectWithValue(getApiError(err, 'Invalid username or password').message);
    }
});

export const register = createAsyncThunk<
    string,
    RegisterRequest,
    { rejectValue: string }
>('auth/register', async (request, { rejectWithValue }) => {
    try
    {
        const { accessToken } = await registerRequest(request);
        return accessToken;
    }
    catch (err)
    {
        return rejectWithValue(getApiError(err, 'Could not create account').message);
    }
});

export const restoreSession = createAsyncThunk('auth/restoreSession', async (_, { dispatch }) => {
    try
    {
        await refreshAccessToken();
    }
    catch (error)
    {
        if (isAxiosError(error) && error.response?.status === 401)
        {
            dispatch(clearTokens());
        }

        throw error;
    }
});

export const logout = createAsyncThunk('auth/logout', async (_, { dispatch }) => {
    try
    {
        await logoutRequest();
    }
    catch
    {
        // the server-side session then just expires on its own
    }
    finally
    {
        dispatch(clearTokens());
    }
});

const authSlice = createSlice({
    name: 'auth',
    initialState,
    reducers: {
        setAccessToken: (state, action: PayloadAction<string>) => {
            state.accessToken = action.payload;
            state.session = 'authenticated';
        },
        clearTokens: (state) => {
            state.accessToken = null;
            state.session = 'anonymous';
        }
    },
    extraReducers: (builder) => {
        builder
            .addCase(restoreSession.rejected, (state) => {
                state.accessToken = null;
                state.session = 'anonymous';
            })
            .addCase(login.pending, (state) => {
                state.status = 'loading';
                state.error = null;
            })
            .addCase(login.fulfilled, (state, action) => {
                state.status = 'succeeded';
                state.accessToken = action.payload;
                state.session = 'authenticated';
            })
            .addCase(login.rejected, (state, action) => {
                state.status = 'failed';
                state.error = action.payload ?? 'Login failed';
            })
            .addCase(register.pending, (state) => {
                state.status = 'loading';
                state.error = null;
            })
            .addCase(register.fulfilled, (state, action) => {
                state.status = 'succeeded';
                state.accessToken = action.payload;
                state.session = 'authenticated';
            })
            .addCase(register.rejected, (state, action) => {
                state.status = 'failed';
                state.error = action.payload ?? 'Registration failed';
            });
    }
});

export const { setAccessToken, clearTokens } = authSlice.actions;
export default authSlice.reducer;
