import { act, cleanup, fireEvent, render, screen, within, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { MonthlyTargets } from './MonthlyTargets';
import type { PilotTargetPeriod } from './pilotClient';

const december: PilotTargetPeriod = {
  organization: 'Atlas Atölye',
  period: '2026-12',
  currency: 'TRY',
  timeZone: 'Europe/Istanbul',
  minorUnits: 2,
  target: '100000',
  revision: '1',
  previousYearCollected: '82500',
  history: [],
};

function json(data: object, status = 200) {
  return new Response(JSON.stringify(data), { status });
}

function requests(read: (period: string | null) => Response | Promise<Response>,
  write: (request: RequestInit) => Response | Promise<Response> = () => new Response(null, { status: 204 })) {
  const fetch = vi.fn((url: string, init: RequestInit = {}) => {
    const request = new URL(url, 'https://pilot.test');
    if (request.pathname === '/api/pilot/csrf') return Promise.resolve(json({ token: 'csrf-test' }));
    if (request.pathname === '/api/pilot/targets') return Promise.resolve(read(request.searchParams.get('period')));
    if (request.pathname.startsWith('/api/pilot/targets/') && init.method === 'PUT') return Promise.resolve(write(init));
    throw new Error('Unexpected pilot request: ' + url);
  });
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

function targetFixture(overrides: Partial<PilotTargetPeriod> = {}) {
  return json({ ...december, ...overrides });
}

function amount() {
  return screen.getByLabelText<HTMLInputElement>('Aylık hedef (TL)');
}

function editAmount(value: string) {
  fireEvent.change(amount(), { target: { value } });
}

function save() {
  return screen.getByRole<HTMLButtonElement>('button', { name: 'Kaydet' });
}

function selectPeriod(value: string) {
  fireEvent.change(screen.getByLabelText('Dönem'), { target: { value } });
}

const ignoreAccessError = () => false;

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

it('loads the selected period and ignores a stale response', async () => {
  let finishFirst!: (response: Response) => void;
  const loading = new Promise<Response>((resolve) => { finishFirst = resolve; });
  requests((period) => period === null ? loading : targetFixture({ period, target: '48000' }));
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  expect(screen.getByRole('status').textContent).toBe('Hedef yükleniyor…');
  selectPeriod('2026-11');
  expect(await screen.findByText('48.000 TL')).toBeDefined();

  await act(async () => { finishFirst(targetFixture()); });
  expect(screen.getByLabelText<HTMLInputElement>('Dönem').value).toBe('2026-11');
  expect(screen.queryByText('100.000 TL')).toBeNull();
});

it('retries the selected period after a load error', async () => {
  const read = vi.fn((period: string | null) => targetFixture({ period: period ?? december.period }));
  read.mockImplementationOnce(() => targetFixture()).mockImplementationOnce(() => json({}, 503));
  requests(read);
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  await screen.findByText('100.000 TL');
  selectPeriod('2026-11');
  expect((await screen.findByRole('alert')).textContent).toBe('Hedef yüklenemedi.');
  fireEvent.click(screen.getByRole('button', { name: 'Tekrar dene' }));
  await screen.findByText('100.000 TL');
  expect(read.mock.calls.map(([period]) => period)).toEqual([null, '2026-11', '2026-11']);
});

it('shows empty target comparison and history separately', async () => {
  requests(() => targetFixture({ target: null, revision: null, previousYearCollected: null }));
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  expect(await screen.findByText('Hedef tanımlanmamış')).toBeDefined();
  expect(screen.getByText('Tahsilat kaydı yok')).toBeDefined();
  expect(screen.getByText('Henüz değişiklik kaydı yok.')).toBeDefined();
  expect(amount().value).toBe('');
});

it('saves once while a submission is pending', async () => {
  let finishSave!: (response: Response) => void;
  const pending = new Promise<Response>((resolve) => { finishSave = resolve; });
  const write = vi.fn<(init: RequestInit) => Promise<Response>>(() => pending);
  const read = vi.fn()
    .mockImplementationOnce(() => targetFixture({ target: null, revision: null }))
    .mockImplementation(() => targetFixture({
      history: [{ actor: 'sahip@pilot.test', changedAt: '2026-12-12T12:00:00Z', previousAmount: null, amount: '100000' }],
    }));
  requests(read, write);
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  await screen.findByLabelText('Aylık hedef (TL)');
  editAmount('100.000');
  fireEvent.click(save());
  await waitFor(() => expect(write).toHaveBeenCalledTimes(1));
  expect(save().disabled).toBe(true);
  expect(screen.getByRole('status').textContent).toBe('Kaydediliyor…');
  await act(async () => { fireEvent.submit(save().closest('form')!); });
  expect(write).toHaveBeenCalledTimes(1);
  expect(JSON.parse(String(write.mock.calls[0][0].body))).toEqual({ amount: '100000', expectedRevision: null });

  finishSave(new Response(null, { status: 204 }));
  expect(await screen.findByText('Hedef kaydedildi.')).toBeDefined();
  const history = await screen.findByRole('table', { name: 'Değişiklik geçmişi' });
  expect(within(history).getByText('Tanımlanmamış')).toBeDefined();
  expect(within(history).getByText('100.000 TL')).toBeDefined();
});

it('validates Turkish amounts without rounding', async () => {
  const write = vi.fn<(init: RequestInit) => Response>(() => new Response(null, { status: 204 }));
  requests(() => targetFixture(), write);
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  await screen.findByLabelText('Aylık hedef (TL)');
  for (const input of ['', '-1', '1.250,501', '1000000000000000', '1,2,3', '0000000000000001', '0'.repeat(28) + '1']) {
    editAmount(input);
    fireEvent.click(save());
    expect(amount().getAttribute('aria-invalid')).toBe('true');
    expect(document.activeElement).toBe(amount());
  }
  expect(write).not.toHaveBeenCalled();
  editAmount('1.250,50');
  fireEvent.click(save());
  await waitFor(() => expect(write).toHaveBeenCalledTimes(1));
  expect(JSON.parse(String(write.mock.calls[0][0].body))).toEqual({ amount: '1250.50', expectedRevision: '1' });
  await screen.findByText('Hedef kaydedildi.');
});

it('keeps a failed draft and reloads on conflict', async () => {
  const read = vi.fn()
    .mockImplementationOnce(() => targetFixture())
    .mockImplementation(() => targetFixture({ target: '110000', revision: '2' }));
  const write = vi.fn()
    .mockImplementationOnce(() => json({ code: 'pilot_target_save_unavailable' }, 503))
    .mockImplementationOnce(() => json({ code: 'pilot_target_conflict' }, 409))
    .mockImplementation(() => new Response(null, { status: 204 }));
  requests(read, write);
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  await screen.findByLabelText('Aylık hedef (TL)');
  editAmount('95.000');
  fireEvent.click(save());
  expect((await screen.findByRole('alert')).textContent).toBe('Hedef kaydedilemedi. Tekrar deneyin.');
  expect(amount().value).toBe('95.000');
  fireEvent.click(save());
  expect((await screen.findByRole('alert')).textContent).toBe('Bu hedef başka bir oturumda değişti.');
  expect(amount().value).toBe('95.000');
  expect(save().disabled).toBe(true);
  fireEvent.click(screen.getByRole('button', { name: 'Güncel hedefi yükle' }));
  await screen.findByText('110.000 TL');
  expect(amount().value).toBe('110.000');
  editAmount('115.000');
  fireEvent.click(save());
  await screen.findByText('Hedef kaydedildi.');
  expect(JSON.parse(write.mock.calls[2][0].body)).toEqual({ amount: '115000', expectedRevision: '2' });
});

it('announces validation and save feedback', async () => {
  requests(() => targetFixture());
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  await screen.findByLabelText('Aylık hedef (TL)');
  selectPeriod('');
  expect(screen.getByRole('alert').textContent).toBe('Geçerli bir ay seçin.');
  expect(screen.queryByRole('button', { name: 'Kaydet' })).toBeNull();
  selectPeriod('2026-12');
  await screen.findByLabelText('Aylık hedef (TL)');
  editAmount('');
  fireEvent.submit(amount().closest('form')!);
  expect(screen.getByRole('alert').textContent).toBe('Hedef tutarını girin.');
  expect(amount().getAttribute('aria-describedby')).toBe(screen.getByRole('alert').id);
  editAmount('0');
  fireEvent.submit(amount().closest('form')!);
  expect((await screen.findByText('Hedef kaydedildi.')).getAttribute('role')).toBe('status');
});

it('displays a configuration error for a currency without minor units', async () => {
  requests(() => targetFixture({ currency: 'XXX', minorUnits: null }));
  render(<MonthlyTargets scope="atlas-owner" onAccessError={ignoreAccessError} />);
  expect((await screen.findByRole('alert')).textContent).toContain('para birimi');
  expect(screen.queryByRole('button', { name: 'Kaydet' })).toBeNull();
});
