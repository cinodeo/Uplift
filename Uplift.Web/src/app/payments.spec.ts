import { FlowerReward } from './flower-reward';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { Payments } from './payments';
import { PaymentSummary } from './payment-api';

const url = '/api/debts/sample/payments';
const summary: PaymentSummary = {
  settlementXp: 0,
  settlementCoins: 0,
  today: '2024-02-29',
  revision: 0,
  paid: 0,
  estimatedBalance: 25,
  excess: 0,
  settledOn: null,
  confirmedBalance: null,
  balanceAsOf: null,
  installments: [],
  history: [],
};
function setup() {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(Payments);
  fixture.componentRef.setInput('debt', { id: 'sample', creditorName: 'Demo' });
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  function render() {
    fixture.detectChanges();
    return root.textContent;
  }
  function click(label: string) {
    const button = Array.from(root.querySelectorAll('button')).find(
      (b) => b.textContent.trim() === label,
    );
    expect(button).toBeDefined();
    button!.click();
    render();
  }
  return {
    app: fixture.componentInstance,
    http: TestBed.inject(HttpTestingController),
    render,
    click,
  };
}
afterEach(() => TestBed.inject(HttpTestingController).verify());

it('recovers from load errors and preserves a request ID after an uncertain result', () => {
  const { app, http, render, click } = setup();
  expect(render()).toContain('Updating');
  http.expectOne(url).flush(null, { status: 500, statusText: 'Unavailable' });
  expect(render()).toContain('Could not load');
  click('Refresh history');
  http.expectOne(url).flush(summary);
  expect(render()).toContain('first due date');
  click('Record payment');
  app.save();
  expect(render()).toContain('Check the amount');
  app.form.patchValue({ amount: 26 });
  app.save();
  app.save();
  const first = http.expectOne({ url, method: 'POST' });
  expect(first.request.body).toMatchObject({
    amount: 26,
    date: summary.today,
    revision: 0,
    kind: 'payment',
  });
  first.error(new ProgressEvent('error'));
  expect(render()).toContain('Retry same request');
  click('Retry same request');
  const retry = http.expectOne(url);
  expect(retry.request.body).toEqual(first.request.body);
  retry.flush({ ...summary, paid: 26, estimatedBalance: 0, excess: 1 });
  expect(render()).toContain('Unverified excess ₱1.00');
  expect(render()).toContain('History updated');
  expect(render()).toContain('first payment on this debt');
});

it('uses server installment amounts, handles stale and invalid submissions, and cancels', () => {
  const { app, http, click, render } = setup();
  http.expectOne(url).flush({
    ...summary,
    revision: 2,
    confirmedBalance: 0,
    balanceAsOf: summary.today,
    installments: [{ due: '2024-01-31', remaining: 12.34, overdue: true }],
  });
  expect(render()).toContain('Overdue');
  click('Record ₱12.34 due 2024-01-31');
  click('Save entry');
  const tick = http.expectOne(url);
  expect(tick.request.body).toMatchObject({
    revision: 2,
    amount: 12.34,
    installmentDue: '2024-01-31',
  });
  tick.flush({ detail: 'Refresh required' }, { status: 409, statusText: 'Conflict' });
  expect(render()).toContain('Refresh required');
  click('Cancel');
  click('Add adjustment');
  app.form.patchValue({ amount: 10, kind: 'waiver' });
  click('Save entry');
  const adjustment = http.expectOne(url);
  expect(adjustment.request.body.kind).toBe('waiver');
  adjustment.flush(null, { status: 400, statusText: 'Invalid' });
  expect(render()).toContain('positive amount');
  expect(app.form.value.amount).toBe(10);
});

describe('settlement celebration', () => {
  // jsdom lacks native dialog methods. Playwright exercises focus, Escape and dismissal.
  const original = Object.getOwnPropertyDescriptor(HTMLDialogElement.prototype, 'showModal');
  beforeEach(() => {
    HTMLDialogElement.prototype.showModal = function () {
      this.open = true;
    };
  });
  afterEach(() => {
    if (original) Object.defineProperty(HTMLDialogElement.prototype, 'showModal', original);
    else Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal');
  });
  it('replays a collected flower with its note and fact without querying the dashboard', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(FlowerReward);
    fixture.componentRef.setInput('source', {
      settled: true,
      species: 'lotus',
      creditorName: 'Sage',
    });
    fixture.detectChanges();
    const dialog = fixture.nativeElement.querySelector('dialog') as HTMLDialogElement;
    expect(dialog.textContent).toContain('You can rise beautifully');
    expect(dialog.textContent).toContain('A lotus anchors itself');
    expect(dialog.querySelector('a')?.href).toContain('nelumbo-nucifera');
    let dismissed = false;
    fixture.componentInstance.dismissed.subscribe(() => (dismissed = true));
    dialog.close = () => {
      dialog.open = false;
    };
    dialog.querySelector('button')!.click();
    expect(dialog.open).toBe(false);
    expect(dismissed).toBe(true);
  });
  it('links corrections and undo, and requires explicit settlement', () => {
    const { http, click, render, app } = setup();
    const entry = { sequence: 1, active: true, kind: 'payment', date: '2024-01-10', amount: 25 };
    const paid = {
      ...summary,
      paid: 25,
      revision: 1,
      estimatedBalance: 0,
      history: [entry],
      installments: [{ due: '2024-01-31', remaining: 0, overdue: false }],
    };
    http.expectOne(url).flush(paid);
    expect(render()).toContain('Settlement still needs confirmation');
    click('Correct');
    expect(app.form.value.date).toBe(entry.date);
    app.form.patchValue({ amount: 22 });
    click('Save entry');
    const correction = http.expectOne(url);
    expect(correction.request.body).toMatchObject({ replaces: 1, amount: 22 });
    correction.flush({
      ...paid,
      revision: 2,
      history: [
        { ...entry, active: false },
        { ...entry, sequence: 2, amount: 22, replaces: 1 },
      ],
    });
    expect(render()).toContain('Superseded');
    click('Undo');
    click('Confirm undo');
    const undo = http.expectOne(url);
    expect(undo.request.body).toMatchObject({ kind: 'undo', replaces: 2, amount: null });
    undo.flush({ ...summary, revision: 3 });
    render();
    click('Confirm settlement');
    click('Creditor confirmed settlement');
    const settle = http.expectOne(url);
    expect(settle.request.body).toMatchObject({ kind: 'settlement', amount: null });
    settle.flush({ ...summary, settledOn: summary.today, settlementXp: 100 });
    expect(render()).toContain('Settlement confirmed');
    expect(render()).toContain('100 XP for this debt');
    expect(render()).toContain('Opening your bloom');
    http.expectOne('/api/dashboard').flush(null, { status: 500, statusText: 'Unavailable' });
    expect(render()).toContain('Your settlement was saved');
    expect(render()).not.toContain('Record payment');
    let returned = false;
    app.back.subscribe(() => (returned = true));
    click('← My debts');
    expect(returned).toBe(true);
  });

  it.each([true, false])(
    'selects only the settled flower for this debt (available %s)',
    (available) => {
      const { http, render, click } = setup();
      http.expectOne(url).flush(summary);
      render();
      click('Confirm settlement');
      click('Creditor confirmed settlement');
      http.expectOne(url).flush({ ...summary, settledOn: summary.today });
      expect(render()).toContain('You earned a flower!');
      http.expectOne('/api/dashboard').flush({
        garden: {
          flowers: [
            { debtId: 'other', settled: true, species: 'lotus' },
            { debtId: 'sample', settled: available, species: 'sunflower', creditorName: 'Demo' },
          ],
        },
      });
      expect(render()).not.toContain('Lotus');
      expect(render()).toContain(available ? 'Sunflower' : 'Visit Milestone');
    },
  );
});

it('shows one active award after refresh and removes it when settlement is undone', () => {
  const { http, render, click } = setup();
  const settled = {
    ...summary,
    revision: 1,
    settlementXp: 100,
    settledOn: summary.today,
    history: [{ sequence: 1, kind: 'settlement', date: summary.today, active: true, amount: null }],
  };
  http.expectOne(url).flush(settled);
  expect(render()).toContain('100 XP for this debt');
  click('Refresh history');
  http.expectOne(url).flush(settled);
  expect(render()!.match(/100 XP/g)).toHaveLength(1);
  click('Undo');
  click('Confirm undo');
  http.expectOne(url).flush({ ...summary, revision: 2 });
  expect(render()).toContain('Settlement reversed');
  expect(render()).not.toContain('100 XP');
  expect(render()).not.toContain('bloomed');
});

it('checks the latest balance before reopening a stale payoff or installment shortcut', () => {
  const { app, http, render, click } = setup();
  http.expectOne(url).flush(summary);
  const due = { due: summary.today, remaining: 25, overdue: false };
  const clearedEstimate = {
    ...summary,
    paid: 25,
    estimatedBalance: 0,
    confirmedBalance: 0,
    balanceAsOf: summary.today,
    installments: [due],
  };
  for (const initial of [null, due]) {
    app.load(initial, initial ? null : 'payoff');
    http.expectOne(url).flush(clearedEstimate);
    expect(render()).toContain('The estimated balance is zero');
    expect(render()).not.toContain('Save entry');
    expect(render()).not.toContain('Record ₱25');
    app.save();
    http.expectNone(url);
    click('Confirm settlement');
    click('Cancel');
    expect(app.editing()).toBeNull();
  }
  app.load(null, 'payoff');
  http.expectOne(url).flush({ ...summary, estimatedBalance: 0 });
  expect(render()).toContain('Entire debt payment');
});

it('pauses a matching payment and retries only the explicitly confirmed request', () => {
  const { app, http, click, render } = setup();
  http.expectOne(url).flush({ ...summary, revision: 1, paid: 10 });
  render();
  function repeat() {
    click('Record payment');
    app.form.patchValue({ amount: 10 });
    click('Save entry');
    const request = http.expectOne(url);
    request.flush({ duplicateSequence: 1 }, { status: 409, statusText: 'Conflict' });
    expect(render()).toContain('Possible duplicate payment');
    expect(render()).toContain('₱10.00');
    expect(render()).toContain('#1');
    expect(render()).not.toContain('Save entry');
    app.save();
    http.expectNone(url);
    return request.request.body;
  }
  repeat();
  click('Cancel payment');
  expect(render()).not.toContain('Possible duplicate payment');
  http.expectNone(url);
  const original = repeat();
  click('Save anyway');
  const confirmed = http.expectOne(url);
  expect(confirmed.request.body).toEqual({ ...original, confirmDuplicateOf: 1 });
  confirmed.error(new ProgressEvent('error'));
  expect(render()).not.toContain('Possible duplicate payment');
  click('Retry same request');
  const retry = http.expectOne(url);
  expect(retry.request.body).toEqual(confirmed.request.body);
  retry.flush({ ...summary, paid: 20, revision: 2 });
  expect(render()).toContain('Total payments ₱20.00');
});
