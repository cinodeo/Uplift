import { test, expect } from '@playwright/test';

test('manage a sample loan on mobile', async ({ page }) => {
  await page.goto('/');
  const button = (name: string) => page.getByRole('button', { name, exact: true });
  await expect(page.getByText('No debts yet')).toBeVisible();
  await button('+ Add debt').press('Enter');
  await button('Save debt').click();
  await expect(page.getByLabel('Creditor or app')).toBeFocused();
  await page.getByLabel('Creditor or app').fill('Sage');
  await page.getByLabel('Principal').fill('90');
  await page.getByLabel('Monthly payment').fill('33.33');
  await page.getByLabel('Interest (%)').fill('2');
  await page.getByLabel('Interest period').selectOption('monthly');
  await page.getByLabel('Term in months').fill('3');
  await page.getByLabel('First due date').fill('2024-02-29');
  await page.getByLabel('Confirmed balance').fill('0');
  await page.getByLabel('Balance as of').fill('2024-03-01');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
  await button('Save debt').click();
  await expect(page.locator('summary')).toContainText('99.99');
  await page.reload();
  await page.getByRole('navigation').getByText('Tracker').click();
  await page.locator('summary').press('Enter');
  await expect(page.getByText(/Confirmed balance/)).toContainText('₱0.00');
  await button('Edit').click();
  await page.getByLabel('Term in months').fill('4');
  await button('Save debt').click();
  await expect(page.locator('summary')).toContainText('133.32');
  await page.locator('summary').click();
  await button('Delete').click();
  await button('Cancel').click();
  await page.locator('summary').click();
  await button('Delete').click();
  await button('Confirm delete').click();
  await expect(page.getByText('No debts yet')).toBeVisible();
});

test('record, retry-safe installment, correct, reverse and confirm settlement', async ({
  page,
  request,
}) => {
  const created = await request.post('/api/debts', {
    data: {
      creditorName: 'Sample payments',
      monthlyPayment: 33.33,
      principalAmount: 90,
      loanTermMonths: 3,
      interestRate: 0,
      firstDueDate: '2024-01-31',
    },
  });
  expect(created.status()).toBe(201);
  await page.goto('/');
  const button = (name: string) => page.getByRole('button', { name, exact: true });
  async function open() {
    await page.getByRole('navigation').getByText('Tracker').click();
    await page
      .locator('details')
      .filter({ hasText: 'Scheduled' })
      .last()
      .locator('summary')
      .click();
    await button('Payments').click();
  }
  await open();
  await button('Record payment').press('Enter');
  await page.getByLabel('Amount (₱)').fill('10');
  await button('Save entry').dblclick();
  await button('Record ₱23.33 due 2024-01-31').click();
  await expect(page.getByLabel('Amount (₱)')).toHaveAttribute('readonly', '');
  await button('Save entry').click();
  await expect(page.getByText('Installment saved. Your payment is in history.')).toBeVisible();
  await expect(page.getByText('Total payments ₱33.33')).toBeVisible();
  await page.reload();
  await open();
  await button('Correct').first().click();
  await page.getByLabel('Amount (₱)').fill('100');
  await button('Save entry').click();
  await expect(page.getByText(/Unverified excess ₱10.01/)).toBeVisible();
  await button('Undo').first().click();
  await button('Confirm undo').click();
  await expect(page.getByText('Total payments ₱10.00')).toBeVisible();
  await button('Add adjustment').click();
  await page.getByLabel('Adjustment type').selectOption('waiver');
  await page.getByLabel('Amount (₱)').fill('89.99');
  await button('Save entry').click();
  await expect(page.locator('.balance')).toHaveText('₱0.00');
  await button('Confirm settlement').click();
  await button('Creditor confirmed settlement').click();
  const reward = page.getByRole('dialog', { name: 'You earned a flower!' });
  await expect(reward.getByText('Lotus', { exact: true })).toBeVisible();
  await expect(reward.locator('app-flower-art svg')).toBeVisible();
  await expect(button('Continue')).toBeFocused();
  await expect(reward.locator('.medal')).toHaveCSS('animation-duration', '1.65s');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await expect(reward.locator('.medal')).toHaveCSS('animation-name', 'none');
  await page.keyboard.press('Escape');
  await expect(reward).toHaveCount(0);
  await expect(page.getByText(/Settlement confirmed on/)).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
  await button('Undo').click();
  await button('Confirm undo').click();
  await expect(button('Record payment')).toBeVisible();
});

test('review a tracker tick and refresh the garden after settlement and undo', async ({ page }) => {
  await page.goto('/');
  const tab = (label: string) => page.getByRole('navigation').getByText(label, { exact: true });
  await expect(page.locator('.xp')).toHaveText('0 XP');
  await tab('Add Debt').click();
  await page.getByLabel('Creditor or app').fill('Sprout demo');
  await page.getByLabel('Principal').fill('50');
  await page.getByLabel('Monthly payment').fill('50');
  await page.getByLabel('Interest (%)').fill('0');
  await page.getByLabel('Term in months').fill('1');
  await page.getByLabel('First due date').fill('2024-02-29');
  await page.getByRole('button', { name: 'Save debt' }).click();
  const tick = page.getByRole('button', { name: /Review payment for Sprout demo/ });
  await tick.press('Enter');
  await expect(page.getByLabel('Amount (₱)')).toHaveValue('50');
  await page.getByRole('button', { name: 'Save entry' }).click();
  await expect(page.getByText('Total payments ₱50.00')).toBeVisible();
  await page.getByText('Confirm settlement', { exact: true }).click();
  await page.getByText('Creditor confirmed settlement', { exact: true }).click();
  await expect(page.getByText(/Settlement confirmed on/)).toBeVisible();
  const reward = page.getByRole('dialog');
  await expect(reward).toContainText('Sprout demo');
  const species = await reward.locator('strong').innerText();
  const message = await reward.locator('p').innerText();
  await reward.getByText('View my garden').click();
  await expect(
    page.locator('app-flower-book .bloomed').filter({ hasText: 'Sprout demo' }),
  ).toHaveCount(1);
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.reload();
  await expect(page.locator('.xp')).toHaveText('100 XP');
  const blossom = page
    .locator('.garden')
    .getByRole('button', { name: 'Replay ' + species + ' for Sprout demo' });
  await blossom.click();
  await expect(reward).toContainText(message);
  await expect(reward.locator('.fact a')).toBeVisible();
  await expect(reward.locator('.medal')).toHaveCSS('animation-duration', '1.65s');
  await page.keyboard.press('Escape');
  await expect(blossom).toBeFocused();
  await expect(page.locator('.xp')).toHaveText('100 XP');
  await tab('Milestone').click();
  await expect(
    page.locator('app-garden-awards .earned').filter({ hasText: 'First debt cleared' }),
  ).toHaveCount(1);
  const plant = page.locator('.badges article').filter({ hasText: 'Sprout demo' });
  await expect(plant).toContainText('Cleared');
  await blossom.press('Enter');
  await expect(reward.locator('strong')).toHaveText(species);
  await reward.getByText('Back to flowers').click();
  await plant.getByRole('button').click();
  await expect(reward).toContainText(message);
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: 'View all plants' }).click();
  await expect(page.getByRole('heading', { name: 'My plants' })).toBeFocused();
  await tab('Tracker').click();
  await page.getByText('See history', { exact: true }).first().click();
  await expect(page.getByText('100 XP for this debt')).toBeVisible();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await page.getByRole('button', { name: 'Undo', exact: true }).click();
  await page.getByRole('button', { name: 'Confirm undo' }).click();
  await expect(page.getByText('Record payment', { exact: true })).toBeVisible();
  await tab('Milestone').click();
  await expect(plant).toContainText('Growing');
  await expect(blossom).toHaveCount(0);
  await expect(plant.getByRole('button')).toHaveCount(0);
  await expect(page.locator('.xp')).toHaveText('0 XP');
  await expect(
    page.locator('app-garden-awards .earned').filter({ hasText: 'First debt cleared' }),
  ).toHaveCount(0);
  await tab('Home').click();
  await expect(page.getByText('Your repayment garden')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

test('custom garden order survives reload, supports paying out of order and resets to current balances', async ({
  page,
  request,
}) => {
  for (const [name, amount] of [
    ['Fern', 2],
    ['Lily', 3],
  ] as const) {
    const created = await request.post('/api/debts', {
      data: {
        creditorName: name,
        monthlyPayment: amount,
        principalAmount: amount,
        loanTermMonths: 1,
        interestRate: 0,
      },
    });
    expect(created.status()).toBe(201);
  }
  const button = (name: string) => page.getByRole('button', { name, exact: true });
  const path = page.locator('app-uplift-path');
  const rows = path.locator('ol li');
  await page.goto('/');
  await button('Uplift Path').click();
  await expect(rows.first()).toContainText('Fern');
  await button('Move Lily up').press('Enter');
  await button('Save order').click();
  await expect(page.getByText('Order saved.')).toBeVisible();
  await page.reload();
  await page.getByRole('navigation').getByText('Tracker').click();
  await button('Uplift Path').click();
  await expect(rows.first()).toContainText('Lily');
  await rows.filter({ hasText: 'Fern' }).getByRole('button', { name: 'Payments' }).click();
  await button('Record payment').click();
  await page.getByLabel('Amount (₱)').fill('1');
  await button('Save entry').click();
  await expect(page.getByText('Total payments ₱1.00')).toBeVisible();
  await button('← Uplift Path').click();
  await expect(rows.first()).toContainText('Lily');
  await button('Reset to Snowball').click();
  await expect(rows.first()).toContainText('Fern');
  await expect(rows.first().locator('b').last()).toHaveText('₱1.00');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

test('open a payment flower and buy an accessory with settlement coins', async ({
  page,
  request,
}) => {
  const loan = await request.post('/api/debts', {
    data: {
      creditorName: 'Petal demo',
      monthlyPayment: 12,
      principalAmount: 12,
      loanTermMonths: 1,
      interestRate: 0,
    },
  });
  expect(loan.status()).toBe(201);
  const url = '/api/debts/' + (await loan.json()).id + '/payments';
  const post = async (revision: number, kind: string, extra: object = {}) => {
    const result = await request.post(url, {
      data: { revision, kind, date: '2024-02-29', requestId: crypto.randomUUID(), ...extra },
    });
    expect(result.status()).toBe(200);
  };
  await post(0, 'payment', { amount: 4 });
  await page.goto('/');
  await page.getByRole('navigation').getByText('Milestone').click();
  const card = page.locator('app-flower-book details').filter({ hasText: 'Petal demo' });
  await expect(card).toHaveCount(1);
  await expect(card).toContainText('Est. 33.3% paid');
  await expect(card.locator('.petals')).toHaveCSS('--paid', '33.3%');
  await expect(card.locator('p')).not.toBeVisible();
  await card.locator('summary').press('Enter');
  await expect(card.locator('p')).toBeVisible();
  await expect(card.locator('a')).toBeVisible();
  const message = await card.locator('p').innerText();
  const fact = await card.locator('small').innerText();
  const source = await card.locator('a').getAttribute('href');
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await post(1, 'payment', { amount: 8 });
  await post(2, 'settlement');
  await page.reload();
  await page.getByRole('navigation').getByText('Milestone').click();
  const earned = page.getByRole('button', { name: /Petal demo.*Replay bloom/ });
  await expect(earned.locator('.stage')).toHaveText(['Full bloom']);
  const apiCalls: string[] = [];
  page.on('request', (req) => {
    if (req.url().includes('/api/')) apiCalls.push(req.url());
  });
  const dialog = page.getByRole('dialog', { name: 'Your collected flower' });
  await earned.click();
  await expect(dialog).toContainText(message);
  await expect(dialog.locator('.fact')).toContainText(fact);
  await expect(dialog.locator('a')).toHaveAttribute('href', source!);
  await expect(dialog.locator('.medal')).toHaveCSS('animation-duration', '1.65s');
  await dialog.getByRole('button', { name: 'Back to flowers' }).click();
  await expect(dialog).toHaveCount(0);
  await expect(earned).toBeFocused();
  for (let attempt = 0; attempt < 3; attempt++) {
    await earned.press('Enter');
    await expect(dialog.locator('.medal')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(dialog).toHaveCount(0);
    await expect(earned).toBeFocused();
  }
  expect(apiCalls).toEqual([]);
  const shop = page.getByRole('button', { name: 'Avatar shop' });
  await shop.click();
  await expect(page.getByText('10 coins available')).toBeVisible();
  const hat = page.getByRole('button', { name: /Honey sunhat/ }).first();
  await hat.click();
  await page.getByRole('button', { name: 'Buy & wear · 6 coins' }).dblclick();
  await expect(page.getByText('4 coins available')).toBeVisible();
  await page.reload();
  await shop.click();
  await expect(hat).toContainText('Wearing');
  await post(3, 'undo', { replaces: 3 });
  await page.reload();
  await shop.click();
  await expect(page.getByText('0 coins available')).toBeVisible();
  await expect(page.getByText(/next 6 coins/)).toBeVisible();
  await expect(hat).toContainText('Wearing');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
  await page.getByRole('navigation').getByText('Milestone').click();
  await expect(card).toHaveCount(1);
  await expect(card.locator('.stage')).toHaveText(['Est. 100% paid · Awaiting confirmation']);
  await expect(earned).toHaveCount(0);
});

test('rename from Tracker, record a partial, finish an installment and record a separate payoff', async ({
  page,
  request,
}) => {
  const created = await request.post('/api/debts', {
    data: {
      creditorName: 'Orchid demo',
      monthlyPayment: 50,
      loanTermMonths: 2,
      interestRate: 0,
      principalAmount: 100,
      firstDueDate: '2024-02-29',
    },
  });
  expect(created.status()).toBe(201);
  await page.goto('/');
  const button = (name: string) => page.getByRole('button', { name, exact: true });
  const loan = (name: string) =>
    page.getByRole('heading', { name, exact: true }).locator('xpath=following-sibling::article[1]');
  await page.getByRole('navigation').getByText('Tracker').click();
  await loan('Orchid demo').getByText('Edit name').press('Enter');
  await page.getByLabel('Creditor or app').fill('Orchid test');
  await button('Save name').click();
  const card = loan('Orchid test');
  await card.getByText('Pay partially').click();
  await page.getByLabel('Amount (₱)').fill('12.50');
  await button('Save entry').click();
  await expect(page.getByText('Total payments ₱12.50')).toBeVisible();
  await page.reload();
  await page.getByRole('navigation').getByText('Tracker').click();
  await card.getByText('Pay in full').click();
  await button('Next installment · ₱37.50 due 2024-02-29').click();
  await expect(page.getByLabel('Amount (₱)')).toHaveValue('37.5');
  await expect(page.getByLabel('Amount (₱)')).toHaveAttribute('readonly', '');
  await button('Save entry').click();
  await expect(page.getByText('Installment saved. Your payment is in history.')).toBeVisible();
  await expect(page.getByText('Total payments ₱50.00')).toBeVisible();
  await button('← My debts').click();
  await card.getByText('Pay in full').click();
  await expect(card.getByText('Already paid? Review settlement')).toBeVisible();
  await button('Entire debt · Enter payoff amount').click();
  await expect(page.getByLabel('Amount (₱)')).toHaveValue('');
  await page.getByLabel('Amount (₱)').fill('50');
  await button('Save entry').click();
  await expect(page.getByText('Total payments ₱100.00')).toBeVisible();
  await expect(button('Confirm settlement')).toBeVisible();
  await button('← My debts').click();
  await expect(card).toContainText('Est. remaining');
  await expect(card.getByText('Pay in full')).toHaveCount(0);
  await page.reload();
  await page.getByRole('navigation').getByText('Tracker').click();
  await card.getByText('Review settlement').click();
  await expect(button('Save entry')).toHaveCount(0);
  await expect(page.getByText('Total payments ₱100.00')).toBeVisible();
  await button('Confirm settlement').click();
  await button('Creditor confirmed settlement').click();
  await expect(page.getByRole('dialog')).toContainText('Orchid test');
  await button('Continue').click();
  await expect(page.getByText('Your plant has bloomed!')).toBeVisible();
  await expect(page.getByText('Total payments ₱100.00')).toBeVisible();
  await button('← My debts').click();
  await expect(card).toContainText('Cleared');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
});

test('warn before an equal payment on the same debt and day, including a later installment', async ({
  page,
  request,
}) => {
  const created = await request.post('/api/debts', {
    data: {
      creditorName: 'Iris demo',
      monthlyPayment: 20,
      principalAmount: 40,
      loanTermMonths: 2,
      interestRate: 0,
      firstDueDate: '2024-01-01',
    },
  });
  expect(created.status()).toBe(201);
  const url = '/api/debts/' + (await created.json()).id + '/payments';
  await page.goto('/');
  await page.getByRole('navigation').getByText('Tracker').click();
  const button = (name: string) => page.getByRole('button', { name, exact: true });
  await button('Review payment for Iris demo due 2024-01-01').click();
  await button('Save entry').click();
  await button('Record ₱20.00 due 2024-02-01').click();
  await button('Save entry').click();
  await expect(page.getByRole('alert')).toContainText('Possible duplicate payment');
  await button('Cancel payment').press('Enter');
  await expect(page.getByRole('alert')).toHaveCount(0);
  expect((await (await request.get(url)).json()).paid).toBe(20);
  await button('Record ₱20.00 due 2024-02-01').click();
  await button('Save entry').click();
  await button('Save anyway').press('Enter');
  await expect(page.getByText('Total payments ₱40.00')).toBeVisible();
  expect((await (await request.get(url)).json()).revision).toBe(2);
});

test('garden switches at Manila sunset and sunrise without reloading and respects reduced motion', async ({
  page,
}) => {
  await page.clock.install({ time: new Date('2026-01-01T09:59:20Z') });
  await page.goto('/');
  const sky = page.locator('app-garden-sky');
  await expect(sky).toBeVisible();
  await expect(sky).not.toHaveClass(/after-dark/);
  await expect(sky.locator('.cloud').first()).toHaveCSS('animation-duration', '18s');
  await page.clock.fastForward(60000);
  await expect(sky).toHaveClass(/after-dark/);
  await expect(sky.locator('.star').first()).toHaveCSS('animation-duration', '3.6s');
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await expect(sky.locator('.star').first()).toHaveCSS('animation-name', 'none');
  await expect(sky.locator('.cloud').first()).toHaveCSS('animation-name', 'none');
  await page.clock.fastForward(12 * 60 * 60 * 1000);
  await expect(sky).not.toHaveClass(/after-dark/);
});
