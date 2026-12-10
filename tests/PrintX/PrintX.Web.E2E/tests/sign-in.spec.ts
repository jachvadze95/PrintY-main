import { randomBytes, randomUUID } from 'node:crypto'
import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'

// A JWT is three base64url parts starting with `eyJ`; token names are the OAuth field names.
const jwtShape = /eyJ[\w-]+\.[\w-]+\.[\w-]*/
const tokenName = /access_token|id_token|refresh_token/i

test('a new user registers, signs in through the BFF, sees the profile and signs out', async ({
  page,
  context,
}) => {
  // Unique per run; the realm uses the email as the username. Never logged or committed.
  const email = `e2e-${randomUUID()}@example.test`
  const password = `Pw-${randomBytes(18).toString('base64url')}`

  await test.step('the signed-out site offers sign in', async () => {
    await page.goto('/')
    await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible()
    await expect(page.getByRole('button', { name: 'Sign out' })).toHaveCount(0)
  })

  await test.step('register on the Keycloak page and return to the app', async () => {
    await page.getByRole('button', { name: 'Sign in' }).click()
    await expect(page).toHaveURL(/\/realms\/printverse\//)

    await page.getByRole('link', { name: 'Register' }).click()
    await page.getByLabel('First name').fill('E2E')
    await page.getByLabel('Last name').fill('Tester')
    await page.getByLabel('Email').fill(email)
    await page.getByLabel('Password', { exact: true }).fill(password)
    await page.getByLabel('Confirm password').fill(password)
    await page.getByRole('button', { name: 'Register' }).click()

    await expect(page.getByRole('button', { name: 'Sign out' })).toBeVisible()
  })

  await test.step('the profile shows the subject and the role user', async () => {
    await page.goto('/profile')
    await expect(page.getByRole('heading', { name: 'Your profile' })).toBeVisible()
    await expect(page.getByText('Signed in as E2E Tester.')).toBeVisible()
    // The subject is the definition that follows the "User ID" term; Keycloak ids are UUIDs.
    const userId = page
      .getByText('User ID', { exact: true })
      .locator('xpath=following-sibling::*[1]')
    await expect(userId).toHaveText(
      /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/,
    )
    await expect(page.getByRole('listitem').filter({ hasText: /^user$/ })).toBeVisible()
  })

  await test.step('no token reaches the browser and the session cookie is HttpOnly', async () => {
    const stored = await page.evaluate(() => ({
      entries: [...Object.entries(localStorage), ...Object.entries(sessionStorage)],
      cookie: document.cookie,
    }))
    for (const [key, value] of stored.entries) {
      expect(key).not.toMatch(tokenName)
      expect(value).not.toMatch(tokenName)
      expect(value).not.toMatch(jwtShape)
    }
    expect(stored.cookie).not.toMatch(tokenName)
    expect(stored.cookie).not.toMatch(jwtShape)

    const cookies = await context.cookies()
    for (const cookie of cookies) {
      expect(cookie.name).not.toMatch(tokenName)
      if (!cookie.httpOnly) {
        expect(cookie.value).not.toMatch(jwtShape)
      }
    }
    const session = cookies.filter((cookie) => cookie.name.endsWith('printx_session'))
    expect(session).toHaveLength(1)
    expect(session[0]?.httpOnly).toBe(true)
  })

  await test.step('the profile page has no serious or critical accessibility violations', async () => {
    const results = await new AxeBuilder({ page }).analyze()
    const serious = results.violations.filter(
      (violation) => violation.impact === 'serious' || violation.impact === 'critical',
    )
    expect(serious.map((violation) => `${violation.id}: ${violation.help}`)).toEqual([])
  })

  await test.step('sign out returns to the signed-out site and guards the profile', async () => {
    await page.getByRole('button', { name: 'Sign out' }).click()
    await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible()

    await page.goto('/profile')
    // Keycloak's own login page: the realm URL and its login form, not the app's header button.
    await expect(page).toHaveURL(/\/realms\/printverse\/protocol\/openid-connect\/auth/)
    const loginForm = page.locator('#kc-form-login')
    await expect(loginForm).toBeVisible()
    await expect(loginForm.getByLabel('Password', { exact: true })).toBeVisible()
    await expect(loginForm.getByRole('button', { name: 'Sign in' })).toBeVisible()
  })
})
