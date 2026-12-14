import { describe, expect, it } from 'vitest';
import { http, HttpResponse } from 'msw';
import authReducer, { clearTokens, login, logout, register, restoreSession, setAccessToken } from './authSlice';
import { server, apiUrl } from '@/test/server';
import { setupTestStore } from '@/test/renderWithProviders';
import { makeAuthState } from '@/test/factories';

const initialState = authReducer(undefined, { type: 'init' });

// cleared by the clearTokens listener, so it shows whether a session ended
const LAST_CHANNELS_KEY = 'lastChannelByServer';

describe('authSlice', () =>
{
    it('starts out checking for a session, with no token', () =>
    {
        expect(initialState).toMatchObject({ accessToken: null, session: 'checking' });
    });

    it.each([
        ['login', login.fulfilled('new-access', 'request', { username: 'alice', password: 'password' })],
        ['register', register.fulfilled('new-access', 'request', { username: 'alice', email: 'alice@example.com', password: 'password' })],
        ['a token refresh', setAccessToken('new-access')]
    ])('keeps the access token in memory only after %s', (_description, action) =>
    {
        const state = authReducer(initialState, action);

        expect(state).toMatchObject({ accessToken: 'new-access', session: 'authenticated' });
        expect(localStorage.length).toBe(0);
    });

    it('keeps the rejection message from a failed login', () =>
    {
        const state = authReducer(initialState, login.rejected(null, 'request', { username: 'alice', password: 'wrong' }, 'Invalid username or password'));

        expect(state).toMatchObject({ status: 'failed', error: 'Invalid username or password', accessToken: null });
    });

    it('clears the token on clearTokens', () =>
    {
        const loggedIn = authReducer(initialState, setAccessToken('new-access'));

        const state = authReducer(loggedIn, clearTokens());

        expect(state).toMatchObject({ accessToken: null, session: 'anonymous' });
    });
});

describe('restoreSession', () =>
{
    it('logs in with the token from a successful refresh', async () =>
    {
        const store = setupTestStore();
        server.use(http.post(apiUrl('/auth/refresh'), () => HttpResponse.json({ success: true, message: '', accessToken: 'restored-access' })));

        await store.dispatch(restoreSession());

        expect(store.getState().auth).toMatchObject({ accessToken: 'restored-access', session: 'authenticated' });
    });

    it('ends the session when the refresh is refused', async () =>
    {
        const store = setupTestStore();
        localStorage.setItem(LAST_CHANNELS_KEY, '{"1":2}');
        server.use(http.post(apiUrl('/auth/refresh'), () => new HttpResponse(null, { status: 401 })));

        await store.dispatch(restoreSession());

        expect(store.getState().auth).toMatchObject({ accessToken: null, session: 'anonymous' });
        expect(localStorage.getItem(LAST_CHANNELS_KEY)).toBeNull();
    });

    it('shows the login page after a network error without ending the session', async () =>
    {
        const store = setupTestStore();
        localStorage.setItem(LAST_CHANNELS_KEY, '{"1":2}');
        server.use(http.post(apiUrl('/auth/refresh'), () => HttpResponse.error()));

        await store.dispatch(restoreSession());

        expect(store.getState().auth).toMatchObject({ accessToken: null, session: 'anonymous' });
        expect(localStorage.getItem(LAST_CHANNELS_KEY)).toBe('{"1":2}');
    });
});

describe('logout', () =>
{
    it('tells the API to end the session, then clears the token', async () =>
    {
        const store = setupTestStore({ auth: makeAuthState() });
        const logoutBodies: string[] = [];
        server.use(http.post(apiUrl('/auth/logout'), async ({ request }) =>
        {
            logoutBodies.push(await request.text());

            return HttpResponse.json({ success: true, message: 'Logout successful', accessToken: '' });
        }));

        await store.dispatch(logout());

        expect(logoutBodies).toEqual(['']);
        expect(store.getState().auth).toMatchObject({ accessToken: null, session: 'anonymous' });
    });

    it('still logs out locally when the request fails', async () =>
    {
        const store = setupTestStore({ auth: makeAuthState() });
        server.use(http.post(apiUrl('/auth/logout'), () => HttpResponse.error()));

        await store.dispatch(logout());

        expect(store.getState().auth).toMatchObject({ accessToken: null, session: 'anonymous' });
    });
});
