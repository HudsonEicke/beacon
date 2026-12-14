import { test as base, expect, type BrowserContext, type Page } from '@playwright/test';
import { uniqueName } from './names';

export interface TestUser
{
    username: string;
    email: string;
    password: string;
    accessToken: string;
}

interface Fixtures
{
    createUser: (prefix: string) => Promise<TestUser>;
    openAs: (user: TestUser, path: string) => Promise<Page>;
    cspViolations: string[];
}

const PASSWORD = 'e2e-password-123';

// the API's CSRF check on /auth requests; the app sends it on every request
export const AUTH_HEADERS = { 'X-Requested-With': 'XMLHttpRequest' };
const HUB_READY_TIMEOUT_MS = 15_000;

// the browser fires securitypolicyviolation whenever the Content-Security-Policy blocks something
async function watchCspViolations(context: BrowserContext, violations: string[])
{
    await context.exposeBinding('reportCspViolation', (_source, violation: string) =>
    {
        violations.push(violation);
    });
    await context.addInitScript(() =>
    {
        document.addEventListener('securitypolicyviolation', event =>
        {
            const report = (window as unknown as { reportCspViolation: (violation: string) => void }).reportCspViolation;
            report(`${event.effectiveDirective} blocked ${event.blockedURI || 'inline code'} on ${event.documentURI}`);
        });
    });
}

export const test = base.extend<Fixtures>({
    // every test fails if the Content-Security-Policy blocked anything in any of its pages
    // eslint-disable-next-line no-empty-pattern -- Playwright requires the object pattern for a fixture with no dependencies
    cspViolations: async ({}, use) =>
    {
        const violations: string[] = [];
        await use(violations);
        expect(violations, 'Content-Security-Policy violations').toEqual([]);
    },

    context: async ({ context, cspViolations }, use) =>
    {
        await watchCspViolations(context, cspViolations);
        await use(context);
    },

    createUser: async ({ request }, use) =>
    {
        await use(async prefix =>
        {
            const username = uniqueName(prefix);
            const email = `${username}@example.com`;

            const response = await request.post('/api/auth/register', { headers: AUTH_HEADERS, data: { username, email, password: PASSWORD } });
            expect(response, await response.text()).toBeOK();
            const { accessToken } = await response.json() as { accessToken: string };

            return { username, email, password: PASSWORD, accessToken };
        });
    },

    // a separate browser context per user, logged in through the context's own request client so the refresh cookie lands in
    // its cookie jar; each context gets its own session, since two sharing one refresh token would look like a stolen token
    openAs: async ({ browser, baseURL, cspViolations }, use) =>
    {
        const contexts: BrowserContext[] = [];

        await use(async (user, path) =>
        {
            const context = await browser.newContext({ baseURL });
            contexts.push(context);
            await watchCspViolations(context, cspViolations);

            const loginResponse = await context.request.post('/api/auth/login', { headers: AUTH_HEADERS, data: { username: user.username, password: user.password } });
            expect(loginResponse, await loginResponse.text()).toBeOK();

            const page = await context.newPage();

            // live updates sent before the hub connects are never delivered, so wait for the SignalR handshake reply;
            // this also fails if WebSockets don't get through Caddy and SignalR falls back to another transport
            let isHubConnected = false;
            page.on('websocket', webSocket =>
            {
                if (webSocket.url().includes('/hubs/chat'))
                {
                    webSocket.on('framereceived', frame =>
                    {
                        if (String(frame.payload).startsWith('{}'))
                        {
                            isHubConnected = true;
                        }
                    });
                }
            });

            await page.goto(path);
            await expect.poll(() => isHubConnected, { message: `the chat hub to connect for ${user.username}`, timeout: HUB_READY_TIMEOUT_MS }).toBe(true);

            return page;
        });

        await Promise.all(contexts.map(context => context.close()));
    },
});

export { expect };
