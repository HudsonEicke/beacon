import { expect, test } from '../support/fixtures';
import { uniqueName } from '../support/names';

test('registers a new account and lands on the friends page', async ({ page }) =>
{
    const username = uniqueName('newuser');

    await page.goto('/register');
    await page.getByLabel('Username').fill(username);
    await page.getByLabel('Email').fill(`${username}@example.com`);
    await page.getByLabel('Password', { exact: true }).fill('e2e-password-123');
    await page.getByLabel('Confirm Password').fill('e2e-password-123');
    await page.getByRole('button', { name: 'Sign up' }).click();

    await expect(page).toHaveURL('/channels/@me');
    await expect(page.getByRole('region', { name: 'Friends' })).toBeVisible();
});

test('logs in, logs out, and needs to log in again to get back in', async ({ page, createUser }) =>
{
    const user = await createUser('login');

    await page.goto('/login');
    await page.getByLabel('Username').fill(user.username);
    await page.getByLabel('Password', { exact: true }).fill(user.password);
    await page.getByRole('button', { name: 'Login' }).click();
    await expect(page).toHaveURL('/channels/@me');

    await page.getByRole('button', { name: 'Log out' }).click();
    await expect(page).toHaveURL('/login');
    expect(await page.context().cookies()).toEqual([]);

    await page.goto('/channels/@me');
    await expect(page).toHaveURL('/login');
});

test('keeps the refresh token out of reach of page scripts', async ({ page, createUser }) =>
{
    const user = await createUser('httponly');

    await page.goto('/login');
    await page.getByLabel('Username').fill(user.username);
    await page.getByLabel('Password', { exact: true }).fill(user.password);
    await page.getByRole('button', { name: 'Login' }).click();
    await expect(page).toHaveURL('/channels/@me');

    const cookies = await page.context().cookies();
    expect(cookies).toEqual([expect.objectContaining({ name: 'beacon_refresh', path: '/api/auth', httpOnly: true, sameSite: 'Strict' })]);
    expect(await page.evaluate(() => document.cookie)).toBe('');
    expect(await page.evaluate(() => localStorage.length)).toBe(0);
});

test('stays logged in after a reload', async ({ openAs, createUser }) =>
{
    const user = await createUser('reload');
    const page = await openAs(user, '/channels/@me');

    await page.reload();

    await expect(page).toHaveURL('/channels/@me');
    await expect(page.getByRole('region', { name: 'Friends' })).toBeVisible();
});

// both tabs refresh with the same cookie on load; without the cross-tab lock the second refresh would look like a stolen token
test('keeps every tab logged in when several reload at once', async ({ openAs, createUser }) =>
{
    const user = await createUser('tabs');
    const firstTab = await openAs(user, '/channels/@me');
    const secondTab = await firstTab.context().newPage();
    await secondTab.goto('/channels/@me');
    await expect(secondTab).toHaveURL('/channels/@me');

    await Promise.all([firstTab.reload(), secondTab.reload()]);

    for (const tab of [firstTab, secondTab])
    {
        await expect(tab).toHaveURL('/channels/@me');
        await expect(tab.getByRole('region', { name: 'Friends' })).toBeVisible();
    }

    await firstTab.reload();
    await expect(firstTab).toHaveURL('/channels/@me');
});

test('refuses a wrong password', async ({ page, createUser }) =>
{
    const user = await createUser('wrongpw');

    await page.goto('/login');
    await page.getByLabel('Username').fill(user.username);
    await page.getByLabel('Password', { exact: true }).fill('not-the-password');
    await page.getByRole('button', { name: 'Login' }).click();

    await expect(page.getByText('Invalid username or password')).toBeVisible();
    await expect(page).toHaveURL('/login');
});

test('sends a logged-out visitor to the login page', async ({ page }) =>
{
    await page.goto('/channels/@me');

    await expect(page).toHaveURL('/login');
});
