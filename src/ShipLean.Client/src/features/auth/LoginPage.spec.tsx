import { expect, test } from '@playwright/experimental-ct-react';
import { confirmUrl } from '@shiplean/core/handoff';
import { AppRoutes } from '../../AppRoutes';
import { componentTestIds } from '../../components/testIds';
import { appTestIds } from '../../testIds';
import {
  meDto,
  projectSummary,
  signInWithPassword,
  stubGoogleInstance,
  stubInstance,
  stubJson,
  stubProxyInstance,
} from './authFixtures';
import { challenge } from '../mobileSignIn/fixtures';
import { authTestIds as ids } from './testIds';

test('LoginPage_WhenOpened_ShouldShowTheInstanceNameAndTheFooter', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(ids.instanceName)).toHaveText(/Larkspur/);
  await expect(page.getByTestId(ids.signInForm)).toContainText('Ask your ShipLean admin');
});

test('LoginPage_WhenReturnUrlIsExternal_ShouldIgnoreIt', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto());
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('SHIP'), projectSummary('PAY')]);
  await mount(<AppRoutes />, {
    hooksConfig: {
      fullWindow: true,
      route: '/login?returnUrl=https%3A%2F%2Fevil.example%2Fp%2FPAY',
    },
  });
  await signInWithPassword(page);
  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('SHIP');
});

test('LoginPage_WhenReturnUrlIsLocal_ShouldOpenIt', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto());
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?returnUrl=%2Fp%2FPAY%2Fbacklogs%2Fstories' },
  });
  await signInWithPassword(page);
  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('PAY');
});

test('LoginPage_WhenSignInFails_ShouldShowTheServersSentence', async ({ mount, page }) => {
  await stubInstance(page);
  // 429, not 401: a 401 makes the API client navigate the test page to /login.
  await stubJson(
    page,
    '/api/auth/login',
    {
      error: 'Incorrect email or password, or the account is locked for now.',
      code: 'rate_limited',
    },
    429,
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await signInWithPassword(page);
  await expect(page.getByTestId(ids.failure)).toHaveText(
    'Incorrect email or password, or the account is locked for now.',
  );
  await expect(page.getByTestId(ids.password)).toHaveValue('');
  await expect(page.getByTestId(ids.password)).toBeFocused();
});

test('LoginPage_WhenStateIsEnded_ShouldShowTheNoteAboveTheForm', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login?state=ended' } });
  await expect(page.getByTestId(ids.note)).toContainText('password was changed or reset');
  await expect(page.getByTestId(ids.signInForm)).toBeVisible();
});

test('LoginPage_WhenStateIsSignedOut_ShouldShowTheNote', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=signed-out' },
  });
  await expect(page.getByTestId(ids.note)).toContainText("You're signed out");
});

test('LoginPage_WhenOneTimePassword_ShouldAskForANewPasswordBeforeAnythingElse', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto({ status: 'oneTimePassword' }));
  let changeBody: unknown = null;
  await page.route('**/api/auth/password', (route) => {
    changeBody = route.request().postDataJSON();
    return route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify(meDto()),
    });
  });
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('PAY')]);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await signInWithPassword(page);

  await expect(page.getByRole('heading', { name: 'Choose your own password' })).toBeVisible();
  await expect(page.getByTestId(ids.changeSubmit)).toBeDisabled();
  await page.getByTestId(ids.newPassword).fill('a-new-password');
  await page.getByTestId(ids.confirmPassword).fill('a-new-password');
  await expect(page.getByTestId(ids.changeSubmit)).toBeEnabled();
  await page.getByTestId(ids.changeSubmit).click();

  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('PAY');
  expect(changeBody).toEqual({ current: 'a-password', new: 'a-new-password' });
});

test('LoginPage_WhenNewPasswordIsTheOneTimePassword_ShouldNotAllowSaving', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto({ status: 'oneTimePassword' }));
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await signInWithPassword(page);

  await page.getByTestId(ids.newPassword).fill('a-password');
  await page.getByTestId(ids.confirmPassword).fill('a-password');
  await expect(page.getByTestId(ids.changeSubmit)).toBeDisabled();
});

test('LoginPage_WhenChangeStateArrivesWithoutPassword_ShouldSignInFirst', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login?state=change' } });
  await expect(page.getByTestId(ids.signInForm)).toBeVisible();
  await expect(page.getByTestId(ids.note)).toContainText('one-time password');
  await expect(page.getByTestId(ids.changeForm)).toHaveCount(0);
});

test('LoginPage_WhenNoProjects_ShouldOfferNewProjectAndImport', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/me', meDto({ hasProjects: false }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=no-projects' },
  });
  await expect(page.getByTestId(ids.noProjects)).toContainText("You're not in any projects yet");
  await expect(page.getByTestId(ids.newProject)).toBeVisible();
  await expect(page.getByTestId(ids.importFromJira)).toHaveAttribute('href', '/import');
  await expect(page.getByTestId(ids.signOut)).toBeVisible();
});

test('LoginPage_WhenCannotCreate_ShouldHideNewProjectAndImport', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/me', meDto({ hasProjects: false, canCreateProjects: false }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=no-projects' },
  });
  await expect(page.getByTestId(ids.noProjects)).toBeVisible();
  await expect(page.getByTestId(ids.newProject)).toHaveCount(0);
  await expect(page.getByTestId(ids.importFromJira)).toHaveCount(0);
});

test('LoginPage_WhenOpened_ShouldTitleThePageWithTheInstanceName', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page).toHaveTitle('Sign in · Larkspur');
});

test('LoginPage_WhenSubmittedWithAnEmptyField_ShouldFocusTheFirstEmptyOne', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await page.getByTestId(ids.signInSubmit).click();
  await expect(page.getByTestId(ids.email)).toBeFocused();
  await page.getByTestId(ids.email).fill('priya@shiplean.local');
  await page.getByTestId(ids.signInSubmit).click();
  await expect(page.getByTestId(ids.password)).toBeFocused();
});

test('LoginPage_WhenSignedIn_ShouldToastWhereItIsOpening', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto());
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?returnUrl=%2Fp%2FPAY%2Fbacklogs%2Fstories' },
  });
  await signInWithPassword(page);
  await expect(page.getByTestId(componentTestIds.toast)).toContainText('Signed in. Opening');
});

test('LoginPage_WhenPasswordSaved_ShouldToastIt', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto({ status: 'oneTimePassword' }));
  await stubJson(page, '/api/auth/password', meDto());
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('PAY')]);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await signInWithPassword(page);
  await page.getByTestId(ids.newPassword).fill('a-new-password');
  await page.getByTestId(ids.confirmPassword).fill('a-new-password');
  await page.getByTestId(ids.changeSubmit).click();
  await expect(page.getByTestId(componentTestIds.toast)).toContainText('Password saved');
});

test('LoginPage_WhenSignOutInsteadOnTheChangeStep_ShouldPostLogout', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/auth/login', meDto({ status: 'oneTimePassword' }));
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await signInWithPassword(page);
  const logout = page.waitForRequest(
    (request) => request.url().endsWith('/api/auth/logout') && request.method() === 'POST',
  );
  await page.route('**/api/auth/logout', (route) => route.fulfill({ status: 204 }));
  await page.route('**/login?state=signed-out', (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: '<html></html>' }),
  );
  await page.getByTestId(ids.signOut).click();
  await logout;
  await page.waitForURL('**/login?state=signed-out');
});

test('LoginPage_WhenSignOutOnTheNoProjectsCard_ShouldPostLogout', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(page, '/api/me', meDto({ hasProjects: false }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=no-projects' },
  });
  const logout = page.waitForRequest(
    (request) => request.url().endsWith('/api/auth/logout') && request.method() === 'POST',
  );
  await page.route('**/api/auth/logout', (route) => route.fulfill({ status: 204 }));
  await page.route('**/login?state=signed-out', (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: '<html></html>' }),
  );
  await page.getByTestId(ids.signOut).click();
  await logout;
  await page.waitForURL('**/login?state=signed-out');
});

// The CT page is not served at /login, where the API client skips its redirect on a 401. Make it look like /login, so
// the 401 tests prove that skip.
const atLoginAddress = (page: Parameters<typeof stubInstance>[0]) =>
  (page as unknown as { evaluate(script: () => void): Promise<void> }).evaluate(() =>
    window.history.replaceState(null, '', '/login'),
  );

const signedOutPage = (page: Parameters<typeof stubInstance>[0], url: string) =>
  page.route(url, (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: '<html></html>' }),
  );

test('LoginPage_WhenProxyModeWithoutAnIdentity_ShouldShowTheProxyMessageAndNoForm', async ({
  mount,
  page,
}) => {
  await atLoginAddress(page);
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', { error: 'Sign in.', code: 'unauthorized' }, 401);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(ids.proxyMessage)).toContainText(
    'no sign-in reached ShipLean. Open ShipLean through its usual address.',
  );
  await expect(page.getByTestId(ids.password)).toHaveCount(0);
  await expect(page.getByTestId(ids.signInSubmit)).toHaveCount(0);
  // The 401 on the sign-in page must not navigate anywhere.
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByTestId(ids.proxyRetry)).toBeVisible();
});

test('LoginPage_WhenProxyModeAndStateIsDisabled_ShouldSayTheAccountIsDisabled', async ({
  mount,
  page,
}) => {
  const meRequests: string[] = [];
  page.on('request', (request) => {
    if (request.url().endsWith('/api/me')) meRequests.push(request.url());
  });
  await stubProxyInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login?state=disabled' } });
  await expect(page.getByTestId(ids.proxyMessage)).toHaveText(
    'Your ShipLean account is disabled. Ask an instance admin to turn it back on.',
  );
  expect(meRequests).toEqual([]);
  await expect(page.getByTestId(ids.password)).toHaveCount(0);
});

test('LoginPage_WhenProxyModeAndStateIsEnded_ShouldSayTheSessionEnded', async ({ mount, page }) => {
  await atLoginAddress(page);
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', { error: 'Sign in.', code: 'unauthorized' }, 401);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login?state=ended' } });
  await expect(page.getByTestId(ids.proxyMessage)).toContainText('Your session ended. Reload');
  await expect(page.getByTestId(ids.password)).toHaveCount(0);
});

test('LoginPage_WhenProxyModeAndSignedIn_ShouldGoToTheReturnUrl', async ({ mount, page }) => {
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('PAY')]);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?returnUrl=%2Fp%2FPAY%2Fbacklogs%2Fstories' },
  });
  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('PAY');
  await expect(page.getByTestId(ids.proxyMessage)).toHaveCount(0);
});

test('LoginPage_WhenProxyModeAndStateIsSignedOutButSignedIn_ShouldGoOn', async ({
  mount,
  page,
}) => {
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('SHIP')]);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=signed-out' },
  });
  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('SHIP');
});

test('LoginPage_WhenProxyModeAndReturnUrlIsExternal_ShouldGoToTheRoot', async ({ mount, page }) => {
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', meDto());
  await stubJson(page, '/api/projects', [projectSummary('SHIP'), projectSummary('PAY')]);
  await mount(<AppRoutes />, {
    hooksConfig: {
      fullWindow: true,
      route: '/login?returnUrl=https%3A%2F%2Fevil.example%2Fp%2FPAY',
    },
  });
  await expect(page.getByTestId(appTestIds.shellTopBar)).toContainText('SHIP');
});

test('LoginPage_WhenProxyModeAndReturnUrlIsAServerPath_ShouldDoAFullLoad', async ({
  mount,
  page,
}) => {
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', meDto());
  await signedOutPage(page, '**/oauth/authorize**');
  await mount(<AppRoutes />, {
    hooksConfig: {
      fullWindow: true,
      route: '/login?returnUrl=%2Foauth%2Fauthorize%3Fclient_id%3Dabc',
    },
  });
  await page.waitForURL('**/oauth/authorize?client_id=abc');
});

test('LoginPage_WhenProxyModeAndTryAgainClicked_ShouldLoadTheReturnUrlFresh', async ({
  mount,
  page,
}) => {
  await atLoginAddress(page);
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', { error: 'Sign in.', code: 'unauthorized' }, 401);
  await signedOutPage(page, '**/p/PAY/backlogs/stories');
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?returnUrl=%2Fp%2FPAY%2Fbacklogs%2Fstories' },
  });
  await page.getByTestId(ids.proxyRetry).click();
  await page.waitForURL('**/p/PAY/backlogs/stories');
});

test('LoginPage_WhenProxyModeAndNoProjects_ShouldShowTheCardAndSignOutToTheProxy', async ({
  mount,
  page,
}) => {
  await stubProxyInstance(page, '/oauth2/sign_out');
  await stubJson(page, '/api/me', meDto({ hasProjects: false }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=no-projects' },
  });
  await expect(page.getByTestId(ids.noProjects)).toContainText("You're not in any projects yet");
  await expect(page.getByTestId(ids.proxyMessage)).toHaveCount(0);
  const logout = page.waitForRequest(
    (request) => request.url().endsWith('/api/auth/logout') && request.method() === 'POST',
  );
  await page.route('**/api/auth/logout', (route) => route.fulfill({ status: 204 }));
  await signedOutPage(page, '**/oauth2/sign_out');
  await page.getByTestId(ids.signOut).click();
  await logout;
  await page.waitForURL('**/oauth2/sign_out');
});

test('LoginPage_WhenProxyModeNoProjectsAndNoSignOutUrl_ShouldHideSignOut', async ({
  mount,
  page,
}) => {
  await stubProxyInstance(page);
  await stubJson(page, '/api/me', meDto({ hasProjects: false }));
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=no-projects' },
  });
  await expect(page.getByTestId(ids.noProjects)).toBeVisible();
  await expect(page.getByTestId(ids.signOut)).toHaveCount(0);
});

test('LoginPage_WhenInstanceReadFails_ShouldShowThePasswordForm', async ({ mount, page }) => {
  await stubJson(page, '/api/auth/instance', { error: 'Nope.', code: 'internal' }, 500);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(ids.signInForm)).toBeVisible();
});

test('LoginPage_WhenGoogleIsOff_ShouldNotShowTheButton', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(ids.signInForm)).toBeVisible();
  await expect(page.getByTestId(ids.googleSignIn)).toHaveCount(0);
});

test('LoginPage_WhenGoogleIsOn_ShouldLinkToGoogleWithTheReturnUrl', async ({ mount, page }) => {
  await stubGoogleInstance(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?returnUrl=%2Fp%2FPAY' },
  });
  await expect(page.getByTestId(ids.googleSignIn)).toHaveText('Sign in with Google');
  await expect(page.getByTestId(ids.googleSignIn)).toHaveAttribute(
    'href',
    '/api/auth/google/start?returnUrl=%2Fp%2FPAY',
  );
});

test('LoginPage_WhenGoogleRefused_ShouldSayWhoToAsk', async ({ mount, page }) => {
  await stubGoogleInstance(page);
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: '/login?state=google-refused' },
  });
  await expect(page.getByTestId(ids.note)).toContainText('Ask your ShipLean admin');
});

const appReturn = confirmUrl('', { challenge, state: 'st-1', device: 'Priya’s Pixel 9' });
const appRoute = `/login?returnUrl=${encodeURIComponent(appReturn)}`;

for (const theme of ['light', 'dark'] as const) {
  test(`for the app at 390x844 ${theme}`, async ({ mount, page }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.emulateMedia({ colorScheme: theme, reducedMotion: 'reduce' });
    await stubInstance(page);
    await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: appRoute } });
    await expect(page.getByTestId(ids.appInfo)).toBeVisible();
    await expect(page).toHaveScreenshot(`for-the-app-390x844.${theme}.png`, {
      animations: 'disabled',
    });
  });
}

test('info line names the device from returnUrl', async ({ mount, page }) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: appRoute } });
  await expect(page.getByTestId(ids.appInfo)).toHaveText(
    'Sign in here to sign in the ShipLean app on Priya’s Pixel 9. You confirm it on the next page.',
  );
  await expect(page.getByTestId(ids.subtitle)).toHaveText('to Larkspur, for the ShipLean app');
});

test('a returnUrl that only starts like the confirm page shows no app subtitle or line', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  const look = `/mobile/sign-inX?${appReturn.slice(appReturn.indexOf('?') + 1)}`;
  await mount(<AppRoutes />, {
    hooksConfig: { fullWindow: true, route: `/login?returnUrl=${encodeURIComponent(look)}` },
  });
  await expect(page.getByTestId(ids.subtitle)).toHaveText('to Larkspur');
  await expect(page.getByTestId(ids.appInfo)).toHaveCount(0);
});

test('the app line stays after a failed sign-in', async ({ mount, page }) => {
  await stubInstance(page);
  await stubJson(
    page,
    '/api/auth/login',
    { error: 'Incorrect email or password.', code: 'rate_limited' },
    429,
  );
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: appRoute } });
  await signInWithPassword(page);
  await expect(page.getByTestId(ids.failure)).toBeVisible();
  await expect(page.getByTestId(ids.appInfo)).toBeVisible();
});

test('LoginPage_WhenOpenedOnADesktop_ShouldGiveEmailThePhoneKeyboardAttributes', async ({
  mount,
  page,
}) => {
  await stubInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  const email = page.getByTestId(ids.email);
  await expect(email).toHaveAttribute('inputmode', 'email');
  await expect(email).toHaveAttribute('autocapitalize', 'off');
  await expect(email).toHaveAttribute('autocorrect', 'off');
  await expect(email).toHaveAttribute('spellcheck', 'false');
  await expect(email).toHaveAttribute('enterkeyhint', 'next');
  await expect(page.getByTestId(ids.password)).toHaveAttribute('enterkeyhint', 'go');
});

test('LoginPage_WhenOpenedOnADesktop_ShouldKeepGoogleAfterTheFieldsAndAutofocus', async ({
  mount,
  page,
}) => {
  await stubGoogleInstance(page);
  await mount(<AppRoutes />, { hooksConfig: { fullWindow: true, route: '/login' } });
  await expect(page.getByTestId(ids.email)).toBeFocused();
  await expect(page.getByTestId(ids.orWithEmail)).toHaveCount(0);
  const password = (await page.getByTestId(ids.password).boundingBox())!;
  const google = (await page.getByTestId(ids.googleSignIn).boundingBox())!;
  expect(google.y).toBeGreaterThan(password.y);
  const submit = (await page.getByTestId(ids.signInSubmit).boundingBox())!;
  const footer = (await page.getByTestId(ids.signInForm).locator('footer').boundingBox())!;
  expect(submit.y).toBeGreaterThan(footer.y);
});
