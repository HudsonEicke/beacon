import { expect, test } from '../support/fixtures';

for (const path of ['/', '/api/health'])
{
    test(`sends the security headers on ${path}`, async ({ request }) =>
    {
        const response = await request.get(path);
        await expect(response).toBeOK();

        const headers = response.headers();
        const contentSecurityPolicy = headers['content-security-policy'];
        expect(contentSecurityPolicy).toContain("default-src 'self'");
        expect(contentSecurityPolicy).toContain("script-src 'self';");
        expect(contentSecurityPolicy).toContain("object-src 'none'");
        expect(contentSecurityPolicy).toContain("frame-ancestors 'none'");

        expect(headers['strict-transport-security']).toBe('max-age=31536000');
        expect(headers['x-content-type-options']).toBe('nosniff');
        expect(headers['referrer-policy']).toBe('no-referrer');
        expect(headers['permissions-policy']).toContain('camera=()');
        expect(headers['cross-origin-opener-policy']).toBe('same-origin');
        expect(headers['x-frame-options']).toBe('DENY');
        expect(headers['server']).toBeUndefined();
    });
}
