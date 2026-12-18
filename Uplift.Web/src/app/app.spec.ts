import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { App } from './app';
import { Debt } from './debts';

const debt: Debt = {
  id: 'a',
  creditorName: 'Sage',
  monthlyPayment: 5,
  principalAmount: 10,
  loanTermMonths: 2,
  interestRate: 0,
  interestPeriod: 'unknown',
  firstDueDate: null,
  confirmedBalance: null,
  balanceAsOf: null,
  legacyDueDate: null,
  totalPayable: 10,
};
const url = '/api/debts';
const feed = '/api/dashboard';
const dashboard = (...items: Debt[]) => ({
  garden: {
    earned: 0,
    spent: 0,
    available: 0,
    pending: 0,
    perSettlement: 10,
    items: [],
    flowers: [],
  },
  xp: { total: 0, perSettlement: 100, badgesEarned: 0 },
  asOf: '2024-02-29',
  total: items.length,
  cleared: 0,
  progressPercent: 0,
  totalPaid: 0,
  paidThisMonth: 0,
  estimatedOutstanding: 10,
  unknownBalances: 0,
  loans: items.map((debt) => ({
    debt,
    paid: 0,
    estimatedBalance: 10,
    settledOn: null,
    next: null,
  })),
  recent: [],
  milestones: [],
  nextMilestone: 'First payment',
});

function setup() {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(App);
  const http = TestBed.inject(HttpTestingController);
  const render = () => {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).textContent;
  };
  return {
    app: fixture.componentInstance,
    http,
    render,
    root: fixture.nativeElement as HTMLElement,
  };
}

afterEach(() => TestBed.inject(HttpTestingController).verify());
describe('Debt management', () => {
  it('recovers from a failed load and groups loans without combining amounts', () => {
    const { app, http, render } = setup();
    expect(render()).toContain('Loading');
    http.expectOne(feed).flush(null, { status: 500, statusText: 'Error' });
    expect(render()).toContain('Try again');
    app.load();
    http.expectOne(feed).flush(dashboard(debt, { ...debt, id: 'b' }));
    app.navigate('tracker');
    expect(app.groups()[0][1]).toHaveLength(2);
    expect(render()).toContain('Balance unconfirmed');
  });

  it('validates, cancels and saves once even on repeated submit', () => {
    const { app, http, render } = setup();
    http.expectOne(feed).flush(dashboard());
    expect(render()).toContain('No debts yet');
    app.open('form');
    app.form.patchValue({ ...debt, creditorName: '  ' });
    app.save();
    expect(render()).toContain('required fields');
    app.form.patchValue({ creditorName: 'Sage', confirmedBalance: 0 });
    app.save();
    expect(render()).toContain('Enter both');
    app.open(null);
    expect(app.form.value.creditorName).toBe('');
    app.open('form');
    app.form.patchValue(debt);
    app.save();
    app.save();
    const post = http.expectOne({ method: 'POST', url });
    expect(post.request.body).not.toHaveProperty('totalPayable');
    expect(post.request.body.firstDueDate).toBeNull();
    post.flush(debt);
    http.expectOne(feed).flush(dashboard(debt));
    expect(render()).toContain('Debt saved');
  });

  it('retains edits on rejection and explains delete conflicts and connection errors', () => {
    const { app, http, render } = setup();
    http.expectOne(feed).flush(dashboard(debt));
    app.open('form', debt);
    app.save();
    http
      .expectOne({ method: 'PUT', url: url + '/a' })
      .flush(null, { status: 400, statusText: 'Invalid' });
    expect(render()).toContain('Check the amounts');
    expect(app.form.value.principalAmount).toBe(10);
    app.open('delete', debt);
    app.remove(debt);
    http
      .expectOne({ method: 'DELETE', url: url + '/a' })
      .flush(null, { status: 409, statusText: 'Conflict' });
    expect(render()).toContain('linked records');
    app.remove(debt);
    http.expectOne(url + '/a').error(new ProgressEvent('error'));
    expect(render()).toContain('Refresh before');
  });
});

it('renders the server progress, distinguishes unknown values and refreshes after payment review', () => {
  const { app, http, render } = setup();
  const next = { due: '2024-02-29', remaining: 5, overdue: false };
  const state = {
    ...dashboard(debt),
    estimatedOutstanding: null,
    unknownBalances: 1,
    loans: [{ debt, paid: 5, estimatedBalance: null, settledOn: null, next }],
    milestones: [
      {
        code: 'first-payment',
        name: 'First payment',
        reached: true,
        earnedOn: '2024-02-28',
        current: 1,
        target: 1,
      },
    ],
    recent: [{ debtId: 'a', creditorName: 'Sage', sequence: 1, date: '2024-02-28', amount: 5 }],
  };
  http.expectOne(feed).flush(state);
  expect(render()).toContain('Unknown');
  expect(render()).toContain('0 of 1 debt cleared');
  app.navigate('milestone');
  expect(render()).toContain('Growing');
  app.navigate('tracker');
  expect(render()).toContain('Unknown');
  app.review(state.loans[0]);
  render();
  http
    .expectOne(url + '/a/payments')
    .flush({ installments: [{ ...next, remaining: 3 }], history: [], today: '2024-02-29' });
  expect(render()).toContain('installment changed');
  app.navigate('home');
  http.expectOne(feed).flush(dashboard());
  expect(render()).toContain('No debts yet');
});
it('opens the earliest installment for confirmation and never submits on navigation', () => {
  const { app, http, render } = setup();
  const next = { due: '2024-02-29', remaining: 5, overdue: false };
  const row = { debt, paid: 0, estimatedBalance: 10, settledOn: null, next };
  http.expectOne(feed).flush({
    ...dashboard(debt),
    loans: [row, { ...row, debt: { ...debt, id: 'b' }, next: { ...next, due: '2024-02-10' } }],
  });
  expect(render()).toContain('Feb 10, 2024');
  expect(render()!.indexOf('Feb 10')).toBeLessThan(
    render()!.indexOf('Feb 29, 2024', render()!.indexOf('Upcoming payments')),
  );
  app.review(row);
  render();
  http
    .expectOne(url + '/a/payments')
    .flush({ installments: [next], history: [], today: '2024-02-29' });
  expect(render()).toContain('Record the remainder');
  expect(app.paymentView()?.form.value.amount).toBe(5);
  http.verify();
});

it('shows confirmed blooms and keeps an unfinished form when Add Debt is pressed again', () => {
  const { app, http, render } = setup();
  http.expectOne(feed).flush({
    ...dashboard(debt),
    cleared: 1,
    progressPercent: 100,
    loans: [{ debt, settledOn: '2024-02-29', paid: 10, estimatedBalance: null, next: null }],
    xp: { total: 100, perSettlement: 100, badgesEarned: 1 },
    milestones: [
      {
        code: 'debt-free',
        name: 'All debts cleared',
        reached: true,
        earnedOn: '2024-02-29',
        current: 1,
        target: 1,
      },
    ],
    nextMilestone: null,
  });
  expect(render()).toContain('100%');
  app.navigate('milestone');
  expect(render()).toContain('Cleared · 2024-02-29');
  expect(render()).toContain('Reached');
  expect(render()).toContain('Your garden is in full bloom');
  expect(render()).toContain('100 XP');
  app.navigate('tracker');
  expect(render()).toContain('See history');
  app.navigate('form');
  app.form.patchValue({ creditorName: 'Sprout' });
  app.navigate('form');
  expect(app.form.value.creditorName).toBe('Sprout');
});

describe('Uplift Path', () => {
  const other = { ...debt, id: 'b', creditorName: 'Maple' };
  const state = {
    ...dashboard(debt, other),
    path: { manual: false, order: ['a', 'b'], review: [], urgent: [] },
  };
  const endpoint = feed + '/path';
  function pathSetup(value: object = state) {
    const context = setup();
    const { app, http, root, render } = context;
    http.expectOne(feed).flush(value);
    app.navigate('path');
    render();
    function click(label: string) {
      const button = Array.from(root.querySelectorAll('button')).find(
        (b) => b.getAttribute('aria-label') === label || b.textContent.trim() === label,
      );
      expect(button).toBeDefined();
      button!.click();
      render();
    }
    return { ...context, click };
  }
  it('previews, cancels, saves once, and restores the server order', () => {
    const { app, http, root, click, render } = pathSetup();
    expect(root.querySelector<HTMLButtonElement>('[aria-label="Move Sage up"]')!.disabled).toBe(
      true,
    );
    expect(root.querySelector<HTMLButtonElement>('[aria-label="Move Maple down"]')!.disabled).toBe(
      true,
    );
    click('Move Maple up');
    expect(root.querySelector('li strong')!.textContent).toBe('Maple');
    click('Cancel');
    expect(root.querySelector('li strong')!.textContent).toBe('Sage');
    click('Move Sage down');
    click('Save order');
    app.savePath(['b', 'a']);
    const save = http.expectOne({ url: endpoint, method: 'PUT' });
    expect(save.request.body).toEqual({
      expectedOrder: ['a', 'b'],
      expectedManual: false,
      order: ['b', 'a'],
    });
    save.flush(null);
    http
      .expectOne(feed)
      .flush({ ...state, path: { ...state.path, manual: true, order: ['b', 'a'] } });
    expect(render()).toContain('Order saved.');
    click('Reset to Snowball');
    const reset = http.expectOne(endpoint);
    expect(reset.request.body).toEqual({
      expectedOrder: ['b', 'a'],
      expectedManual: true,
      order: [],
    });
    reset.flush(null);
    http.expectOne(feed).flush(state);
    expect(render()).toContain('Snowball restored.');
    click('← My debts');
    expect(app.page()).toBe('tracker');
  });
  it('handles stale changes, network failures and refresh without claiming success', () => {
    const { http, click, render } = pathSetup();
    click('Move Sage down');
    click('Save order');
    http.expectOne(endpoint).flush(null, { status: 409, statusText: 'Conflict' });
    expect(render()).toContain('The order changed');
    click('Refresh path');
    http.expectOne(feed).flush(state);
    expect(render()).toContain('Smallest balance first');
    click('Move Sage down');
    click('Save order');
    http.expectOne(endpoint).error(new ProgressEvent('error'));
    expect(render()).toContain('Could not confirm');
    expect(render()).toContain('Preview your order');
  });
  it('keeps overdue, zero and unknown balances visible when nothing ranks', () => {
    const { render, click, http } = pathSetup({
      ...state,
      path: { ...state.path, order: [], urgent: ['a', 'b'], review: ['a', 'b'] },
      loans: state.loans.map((row, i) => ({
        ...row,
        estimatedBalance: i ? 0 : null,
        next: { remaining: 3, due: i ? '2024-02-29' : '2024-02-28', overdue: !i },
      })),
    });
    for (const text of [
      'Overdue ·',
      'Due today',
      'Unknown balance',
      'Zero estimate',
      'No positive balances',
    ])
      expect(render()).toContain(text);
    click('Review');
    http
      .expectOne(url + '/a/payments')
      .flush({ history: [], installments: [], today: '2024-02-29' });
    expect(render()).toContain('← Uplift Path');
  });
  it('shows an empty garden before any debts are tracked', () => {
    const { render } = pathSetup({ ...dashboard(), path: { ...state.path, order: [] } });
    expect(render()).toContain('Add a debt to start your path');
  });
});

it('uses the server XP rate, dates and targets for garden badges', () => {
  const { app, http, root, render } = setup();
  const items = [debt, { ...debt, id: 'b' }, { ...debt, id: 'c' }];
  const view = dashboard(...items);
  http.expectOne(feed).flush({
    ...view,
    cleared: 1,
    progressPercent: 33.3,
    xp: { total: 125, perSettlement: 125, badgesEarned: 2 },
    loans: view.loans.map((row, i) => (i ? row : { ...row, paid: 10, settledOn: '2024-02-29' })),
    milestones: [
      {
        code: 'first-payment',
        name: 'First payment',
        earnedOn: '2024-02-25',
        current: 1,
        target: 1,
        reached: true,
      },
      {
        code: 'first-clear',
        name: 'First debt cleared',
        earnedOn: '2024-02-29',
        current: 1,
        target: 1,
        reached: true,
      },
      {
        code: 'halfway',
        name: 'Halfway there',
        earnedOn: null,
        current: 1,
        target: 2,
        reached: false,
      },
      {
        code: 'debt-free',
        name: 'All debts cleared',
        earnedOn: null,
        current: 1,
        target: 3,
        reached: false,
      },
    ],
    nextMilestone: 'Halfway there',
  });
  expect(render()).toContain('125 XP');
  app.navigate('milestone');
  expect(render()).toContain('2 of 4 earned');
  expect(render()).toContain('Feb 25, 2024');
  expect(render()).toContain('Feb 29, 2024');
  expect(root.querySelector('.next')!.textContent).toContain('1 of 2 cleared');
  expect(root.querySelectorAll('.credit')).toHaveLength(1);
  expect(root.querySelector('.credit')!.textContent).toContain('125 XP');
  expect(render()).not.toContain('full bloom');
});
it('shows no earned badges or debt freedom in an empty garden', () => {
  const { app, http, render } = setup();
  http.expectOne(feed).flush({
    ...dashboard(),
    nextMilestone: null,
    milestones: [
      {
        code: 'first-payment',
        name: 'First payment',
        earnedOn: null,
        current: 0,
        target: 1,
        reached: false,
      },
      {
        code: 'debt-free',
        name: 'All debts cleared',
        earnedOn: null,
        current: 0,
        target: 0,
        reached: false,
      },
    ],
  });
  app.navigate('milestone');
  expect(render()).toContain('0 XP');
  expect(render()).toContain('0 of 2 earned');
  expect(render()).toContain('Awaiting a debt');
  expect(render()).not.toContain('full bloom');
});

describe('Pip and the flower collection', () => {
  it('matches earned flowers by debt even with identical names and prioritizes the latest four', () => {
    const { app, root, render, http } = setup();
    const view = dashboard(...Array.from({ length: 7 }, (_, i) => ({ ...debt, id: String(i) })));
    const species = ['lotus', 'hibiscus', 'lavender', 'sunflower', 'morning-glory', 'dandelion'];
    http.expectOne(feed).flush({
      ...view,
      loans: view.loans.map((loan, i) => ({ ...loan, settledOn: i ? view.asOf : null })),
      garden: {
        ...view.garden,
        flowers: species.map((name, i) => ({
          debtId: String(5 - i),
          species: name,
          settled: true,
          date: '2024-02-' + (28 - i),
          creditorName: 'Sage',
        })),
      },
    });
    render();
    const labels = (selector: string) =>
      Array.from(root.querySelectorAll(selector + ' app-plant button'), (b) =>
        b.getAttribute('aria-label'),
      );
    expect(labels('.plants')).toEqual(
      ['Lotus', 'Hibiscus', 'Lavender', 'Sunflower'].map((name) => 'Replay ' + name + ' for Sage'),
    );
    app.navigate('milestone');
    render();
    expect(labels('.badges')).toEqual(
      ['Morning glory', 'Sunflower', 'Lavender', 'Hibiscus', 'Lotus'].map(
        (name) => 'Replay ' + name + ' for Sage',
      ),
    );
  });

  it('grows flowers per debt and reserves full bloom for confirmed settlements', () => {
    const { app, root, http, render } = setup();
    const view = dashboard(debt, { ...debt, id: 'b' }, { ...debt, id: 'c' });
    http.expectOne(feed).flush({
      ...view,
      loans: [
        { ...view.loans[0], estimatedBalance: 0 },
        { ...view.loans[1], settledOn: view.asOf },
        { ...view.loans[2], estimatedBalance: null },
      ],
      garden: {
        ...view.garden,
        flowers: [100, null, null, 12.5].map((paidPercent, i) => ({
          debtId: String(i),
          settled: i === 1,
          paidPercent,
          species: 'lotus',
          creditorName: 'Sage',
          date: view.asOf,
        })),
      },
    });
    app.navigate('milestone');
    render();
    expect(root.querySelectorAll('app-flower-book button[aria-haspopup=dialog]')).toHaveLength(1);
    expect(root.querySelector('app-flower-book h2')?.textContent).toContain('1 collected');
    expect(
      Array.from(root.querySelectorAll('app-flower-book .stage'), (el) => el.textContent.trim()),
    ).toEqual([
      'Est. 100% paid · Awaiting confirmation',
      'Full bloom',
      'Balance unknown',
      'Est. 12.5% paid',
    ]);
  });

  const hat = {
    code: 'sunhat',
    name: 'Honey sunhat',
    slot: 'head',
    price: 6,
    owned: false,
    equipped: false,
  } as const;
  const base = dashboard();
  const view = { ...base, garden: { ...base.garden, earned: 10, available: 10, items: [hat] } };
  const endpoint = '/api/garden/items/sunhat';
  function visit() {
    const context = setup();
    const { app, http, render, root } = context;
    http.expectOne(feed).flush(view);
    app.navigate('shop');
    render();
    function click(label: string) {
      const button = Array.from(root.querySelectorAll('button')).find((b) =>
        b.textContent.includes(label),
      )!;
      expect(button).toBeDefined();
      button.click();
      render();
    }
    return { ...context, click };
  }
  it('tries on without buying, submits only the item and action, then supports remove and wear', () => {
    const { app, http, click, render, root } = visit();
    click('Honey sunhat');
    expect(render()).toContain('Trying on Honey sunhat');
    click('Cancel');
    expect(render()).not.toContain('Trying on');
    click('Honey sunhat');
    click('Buy & wear');
    app.changeOutfit({ item: hat, action: 'buy' });
    const request = http.expectOne({ method: 'PUT', url: endpoint });
    expect(request.request.body).toEqual({ action: 'buy' });
    request.flush(null);
    const inventory = (equipped: boolean) => ({
      ...view,
      garden: {
        ...view.garden,
        available: 4,
        spent: 6,
        items: [{ ...hat, owned: true, equipped }],
      },
    });
    http.expectOne(feed).flush(inventory(true));
    expect(render()).toContain('4 coins available');
    expect(root.querySelector('.item')!.textContent).toContain('Wearing');
    click('Honey sunhat');
    click('Remove Honey sunhat');
    const remove = http.expectOne(endpoint);
    expect(remove.request.body.action).toBe('remove');
    remove.flush(null);
    http.expectOne(feed).flush(inventory(false));
    expect(render()).toContain('Honey sunhat removed');
    click('Honey sunhat');
    click('Wear Honey sunhat');
    const wear = http.expectOne(endpoint);
    expect(wear.request.body.action).toBe('wear');
    wear.flush(null);
    http.expectOne(feed).flush(inventory(true));
    expect(render()).toContain('Honey sunhat equipped');
  });
  it('handles uncertain saves and stale balances without spending locally', () => {
    const { http, click, render, root } = visit();
    click('Honey sunhat');
    click('Buy & wear');
    http.expectOne(endpoint).error(new ProgressEvent('error'));
    expect(render()).toContain('Could not confirm');
    click('Buy & wear');
    http.expectOne(endpoint).flush(null, { status: 409, statusText: 'Conflict' });
    expect(render()).toContain('balance changed');
    click('Refresh shop');
    http.expectOne(feed).flush({ ...view, garden: { ...view.garden, available: 0, pending: 4 } });
    expect(render()).toContain('next 4 coins');
    click('Honey sunhat');
    expect(root.querySelector<HTMLButtonElement>('.purse button')!.disabled).toBe(true);
  });
  it('renders a distinct illustration, source and hidden note for each species', () => {
    const { app, root, http, render } = setup();
    const species = ['lotus', 'sunflower', 'morning-glory', 'hibiscus', 'lavender', 'dandelion'];
    http.expectOne(feed).flush({
      ...base,
      garden: {
        ...base.garden,
        flowers: species.map((species, i) => ({
          species,
          creditorName: 'Sprout',
          date: '2024-02-29',
          settled: false,
          paidPercent: 10,
          debtId: String(i),
        })),
      },
    });
    app.navigate('milestone');
    render();
    const flowers = Array.from(root.querySelectorAll('app-flower-book details'));
    expect(flowers).toHaveLength(6);
    expect(new Set(flowers.map((f) => f.querySelector('svg')!.innerHTML)).size).toBe(6);
    expect(new Set(flowers.map((f) => f.querySelector('p')!.textContent)).size).toBe(6);
    for (const f of flowers) {
      expect(f.hasAttribute('open')).toBe(false);
      expect(f.querySelector('a')!.href).toMatch(/^https:\/\/plants.ces.ncsu.edu\/plants\//);
    }
  });
});

it('renames only the selected loan, rejects blank labels and preserves the input after a failed save', () => {
  const { app, render, http } = setup();
  http.expectOne(feed).flush(dashboard(debt));
  app.open('rename', debt);
  expect(render()).toContain('Save name');
  app.form.controls.creditorName.setValue('   ');
  app.rename(debt);
  expect(render()).toContain('Enter a creditor');
  app.form.controls.creditorName.setValue('  Cedar  ');
  app.rename(debt);
  app.rename(debt);
  const rename = http.expectOne({ method: 'PUT', url: url + '/a/creditor' });
  expect(rename.request.body).toEqual({ creditorName: 'Cedar' });
  rename.flush(null, { status: 500, statusText: 'Unavailable' });
  expect(render()).toContain('Could not confirm');
  expect(app.form.controls.creditorName.value).toBe('  Cedar  ');
  app.rename(debt);
  http.expectOne(url + '/a/creditor').flush(null);
  http.expectOne(feed).flush(dashboard({ ...debt, creditorName: 'Cedar' }));
  expect(render()).toContain('Name updated');
  expect(render()).toContain('Cedar');
});

it('opens partial and payoff forms without charging the estimate or settling a stale loan', () => {
  const { app, render, http } = setup();
  http.expectOne(feed).flush(dashboard(debt));
  const ledger = {
    paid: 0,
    revision: 0,
    today: '2024-02-29',
    estimatedBalance: 10,
    history: [],
    installments: [],
    confirmedBalance: null,
  };
  const payments = url + '/a/payments';
  app.record(debt, 'partial');
  render();
  http.expectOne(payments).flush(ledger);
  expect(render()).toContain('Partial payment');
  expect(app.paymentView()?.form.value.amount).toBeNull();
  app.open(null);
  render();
  app.record(debt, 'payoff');
  render();
  http.expectOne(payments).flush(ledger);
  expect(render()).toContain('Entire debt payment');
  expect(app.paymentView()?.form.value.amount).toBeNull();
  app.paymentView()!.form.patchValue({ amount: 9.75 });
  app.paymentView()!.save();
  const request = http.expectOne({ url: payments, method: 'POST' });
  expect(request.request.body).toMatchObject({
    amount: 9.75,
    kind: 'payment',
    installmentDue: null,
  });
  request.flush({ ...ledger, paid: 9.75, estimatedBalance: 0.25, revision: 1 });
  expect(render()).toContain('Confirm settlement separately');
  app.paymentView()!.save();
  http.expectNone(payments);
  app.open(null);
  render();
  app.record(debt, 'payoff');
  render();
  http.expectOne(payments).flush({ ...ledger, estimatedBalance: 0, paid: 10 });
  expect(render()).toContain('The estimated balance is zero');
  expect(app.paymentView()?.editing()).toBeNull();
  app.open(null);
  render();
  app.record(debt, 'payoff');
  render();
  http.expectOne(payments).flush({ ...ledger, settledOn: ledger.today });
  expect(render()).toContain('Settlement confirmed');
  expect(app.paymentView()?.editing()).toBeNull();
});
