import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { PilotApp } from './PilotApp';

const scorecard = {
  organization: 'Atlas Atölye',
  scorecard: { period: '2026-12', currency: 'TRY', target: '100000', collected: '25000', progressPercent: '25' },
};

function json(data: object, status = 200) {
  return new Response(JSON.stringify(data), { status });
}

function requests(routes: Record<string, (init?: RequestInit) => Response | Promise<Response>>) {
  const fetch = vi.fn((url: string, init?: RequestInit) => {
    const action = url.split('/').at(-1)!;
    if (action === 'csrf') return Promise.resolve(json({ token: 'csrf-test' }));
    if (action === 'session' && !routes.session) return Promise.resolve(json({}, 401));
    if (!routes[action]) throw new Error('Unexpected pilot request: ' + action);
    return Promise.resolve(routes[action](init));
  });
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

async function fillLogin() {
  fireEvent.change(await screen.findByLabelText('E-posta'), { target: { value: 'pilot@example.test' } });
  fireEvent.change(screen.getByLabelText('Parola'), { target: { value: 'Example-12!' } });
}

function submitLogin() {
  fireEvent.click(screen.getByRole('button', { name: 'Giriş yap' }));
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe('pilot access', () => {
  it('offers the target screen to owners on the scorecard', async () => {
    requests({
      session: () => json({ canReadScorecard: true, canManageTargets: true, targetScope: 'atlas-owner' }),
      scorecard: () => json(scorecard),
    });
    render(<PilotApp />);
    const link = await screen.findByRole('link', { name: 'Hedefler' });
    expect(link.getAttribute('href')).toBe('/hedefler');
  });

  it('denies the target screen to members without target permission', async () => {
    const targets = vi.fn(() => json({}));
    requests({ session: () => json({ canReadScorecard: true, canManageTargets: false }), targets });
    render(<PilotApp view="targets" />);
    expect(await screen.findByRole('heading', { name: 'Hedeflere erişiminiz yok' })).toBeDefined();
    expect(targets).not.toHaveBeenCalled();
  });

  it.each([401, 403])('drops visible targets after access is lost (%s)', async (status) => {
    requests({
      session: () => json({ canReadScorecard: true, canManageTargets: true, targetScope: 'atlas-owner' }),
      targets: () => json({
        organization: 'Atlas Atölye', period: '2026-12', currency: 'TRY', timeZone: 'Europe/Istanbul',
        minorUnits: 2, target: '100000', revision: '1', previousYearCollected: '82500',
        history: [{ actor: 'owner@pilot.test', changedAt: '2026-12-12T12:00:00Z', previousAmount: null, amount: '100000' }],
      }),
      '2026-12': () => json({}, status),
    });
    render(<PilotApp view="targets" />);
    const amount = await screen.findByLabelText('Aylık hedef (TL)');
    fireEvent.change(amount, { target: { value: '50.000' } });
    expect(screen.getByText('owner@pilot.test')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }));
    expect(await screen.findByRole('heading', {
      name: status === 401 ? 'Oturum aç' : 'Hedeflere erişiminiz yok',
    })).toBeDefined();
    expect(screen.queryByText('owner@pilot.test')).toBeNull();
    expect(screen.queryByLabelText('Aylık hedef (TL)')).toBeNull();
  });

  it('rechecks the session and clears an open form after scope changes', async () => {
    const session = vi.fn()
      .mockImplementationOnce(() => json({ canReadScorecard: true, canManageTargets: true, targetScope: 'atlas-owner' }))
      .mockImplementation(() => json({ canReadScorecard: true, canManageTargets: true, targetScope: 'deniz-owner' }));
    const targets = (init?: RequestInit) => {
      const scope = new Headers(init?.headers).get('X-Pilot-Target-Scope');
      return json({
        organization: scope === 'atlas-owner' ? 'Atlas Atölye' : 'Deniz Atölye', period: '2026-12',
        currency: 'TRY', timeZone: 'Europe/Istanbul', minorUnits: 2, target: null, revision: null,
        previousYearCollected: null, history: [],
      });
    };
    const write = vi.fn(() => json({ code: 'pilot_target_scope_changed' }, 403));
    const fetch = requests({ session, targets, '2026-12': write });
    render(<PilotApp view="targets" />);
    expect(await screen.findByText('Atlas Atölye')).toBeDefined();
    fireEvent.change(screen.getByLabelText('Aylık hedef (TL)'), { target: { value: '50.000' } });
    fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }));
    expect(await screen.findByText('Deniz Atölye')).toBeDefined();
    expect(screen.queryByText('Atlas Atölye')).toBeNull();
    expect(screen.getByLabelText<HTMLInputElement>('Aylık hedef (TL)').value).toBe('');
    expect(write).toHaveBeenCalledTimes(1);
    const saveRequest = fetch.mock.calls.find(([url]) => url.endsWith('/targets/2026-12'));
    expect(new Headers(saveRequest?.[1]?.headers).get('X-Pilot-Target-Scope')).toBe('atlas-owner');
  });

  it('preserves the selected period and failed draft during a same-account recheck', async () => {
    let finishRecheck!: (response: Response) => void;
    const rechecking = new Promise<Response>((resolve) => { finishRecheck = resolve; });
    const permissions = { canReadScorecard: true, canManageTargets: true, targetScope: 'atlas-owner' };
    const session = vi.fn().mockImplementationOnce(() => json(permissions)).mockImplementation(() => rechecking);
    const target = {
      organization: 'Atlas Atölye', currency: 'TRY', timeZone: 'Europe/Istanbul', minorUnits: 2,
      target: '84000', revision: '1', previousYearCollected: null, history: [],
    };
    requests({
      session,
      targets: () => json({ ...target, period: '2026-12' }),
      'targets?period=2026-11': () => json({ ...target, period: '2026-11' }),
      '2026-11': () => json({ code: 'pilot_target_save_unavailable' }, 503),
    });
    render(<PilotApp view="targets" />);
    await screen.findByLabelText('Aylık hedef (TL)');
    fireEvent.change(screen.getByLabelText('Dönem'), { target: { value: '2026-11' } });
    const amount = await screen.findByLabelText<HTMLInputElement>('Aylık hedef (TL)');
    fireEvent.change(amount, { target: { value: '90.000' } });
    fireEvent.click(screen.getByRole('button', { name: 'Kaydet' }));
    await screen.findByText('Hedef kaydedilemedi. Tekrar deneyin.');

    fireEvent(window, new PageTransitionEvent('pageshow', { persisted: true }));
    expect(screen.getByRole('status').textContent).toBe('Oturum denetleniyor…');
    expect(screen.queryByRole('button', { name: 'Kaydet' })).toBeNull();
    await act(async () => { finishRecheck(json(permissions)); });

    expect(screen.getByRole('heading', { name: 'Aylık gelir hedefleri' })).toBeDefined();
    expect(screen.getByLabelText<HTMLInputElement>('Dönem').value).toBe('2026-11');
    expect(screen.getByLabelText<HTMLInputElement>('Aylık hedef (TL)').value).toBe('90.000');
    expect(screen.getByRole('alert').textContent).toBe('Hedef kaydedilemedi. Tekrar deneyin.');
  });

  it('keeps the target draft hidden until the newest recheck completes', async () => {
    let finishOlder!: (response: Response) => void;
    let finishNewest!: (response: Response) => void;
    const older = new Promise<Response>((resolve) => { finishOlder = resolve; });
    const newest = new Promise<Response>((resolve) => { finishNewest = resolve; });
    const permissions = { canReadScorecard: true, canManageTargets: true, targetScope: 'atlas-owner' };
    const session = vi.fn()
      .mockImplementationOnce(() => json(permissions))
      .mockReturnValueOnce(older)
      .mockReturnValueOnce(newest);
    requests({
      session,
      targets: () => json({
        organization: 'Atlas Atölye', period: '2026-12', currency: 'TRY', timeZone: 'Europe/Istanbul',
        minorUnits: 2, target: null, revision: null, previousYearCollected: null, history: [],
      }),
    });
    render(<PilotApp view="targets" />);
    const amount = await screen.findByLabelText<HTMLInputElement>('Aylık hedef (TL)');
    fireEvent.change(amount, { target: { value: '90.000' } });

    fireEvent(window, new PageTransitionEvent('pageshow', { persisted: true }));
    expect(session).toHaveBeenCalledTimes(2);
    expect(screen.queryByRole('button', { name: 'Kaydet' })).toBeNull();

    // Resolve the old request in the same task that starts the next session check.
    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));
    finishOlder(json(permissions));
    await waitFor(() => expect(session).toHaveBeenCalledTimes(3));
    expect(screen.queryByRole('button', { name: 'Kaydet' })).toBeNull();

    finishNewest(json(permissions));
    await screen.findByRole('button', { name: 'Kaydet' });
    expect(amount.value).toBe('90.000');
  });

  it('validates fields and prevents duplicate submission while signing in', async () => {
    let resolveLogin!: (response: Response) => void;
    const response = new Promise<Response>((resolve) => { resolveLogin = resolve; });
    const fetch = requests({ login: () => response });
    render(<PilotApp />);

    await screen.findByLabelText('E-posta');
    submitLogin();
    expect(screen.getByText('E-posta adresinizi girin.')).toBeDefined();
    expect(screen.getByText('Parolanızı girin.')).toBeDefined();
    fireEvent.change(screen.getByLabelText('E-posta'), { target: { value: 'invalid' } });
    submitLogin();
    expect(screen.getByText('Geçerli bir e-posta adresi girin.')).toBeDefined();

    await fillLogin();
    submitLogin();
    expect(await screen.findByText('Giriş yapılıyor…')).toBeDefined();
    const submit = screen.getByRole<HTMLButtonElement>('button', { name: 'Giriş yap' });
    const loginRequests = () => fetch.mock.calls.filter(([url]) => url.endsWith('/login'));
    expect(submit.disabled).toBe(true);
    await waitFor(() => expect(loginRequests()).toHaveLength(1));

    await act(async () => {
      fireEvent.submit(submit.closest('form')!);
    });
    expect(loginRequests()).toHaveLength(1);
    resolveLogin(json({ canReadScorecard: false }));
    expect(await screen.findByRole('heading', { name: 'Karneye erişiminiz yok' })).toBeDefined();
  });

  it('shows a generic login error and permits retry', async () => {
    const login = vi.fn()
      .mockImplementationOnce(() => json({ code: 'pilot_login_invalid' }, 401))
      .mockImplementationOnce(() => json({ code: 'pilot_login_unavailable' }, 503))
      .mockImplementation(() => json({ canReadScorecard: true }));
    requests({ login, scorecard: () => json(scorecard) });
    render(<PilotApp />);
    await fillLogin();
    submitLogin();
    expect((await screen.findByRole('alert')).textContent).toBe('E-posta veya parola hatalı.');
    submitLogin();
    expect(await screen.findByText('Giriş şu anda yapılamıyor. Tekrar deneyin.')).toBeDefined();
    submitLogin();
    expect(await screen.findByText('25.000 TL')).toBeDefined();
  });

  it.each([true, false])('shows the organization scorecard or access denied after login (%s)', async (allowed) => {
    const response = vi.fn(() => json(scorecard));
    requests({ login: () => json({ canReadScorecard: allowed }), scorecard: response });
    render(<PilotApp />);
    await fillLogin();
    submitLogin();
    if (allowed) {
      expect(await screen.findByText(/Atlas Atölye/)).toBeDefined();
      expect(screen.getByText('100.000 TL')).toBeDefined();
    } else {
      expect(await screen.findByRole('heading', { name: 'Karneye erişiminiz yok' })).toBeDefined();
      expect(screen.queryByText('100.000 TL')).toBeNull();
      expect(response).not.toHaveBeenCalled();
    }
  });

  it('clears the scorecard when the session is lost', async () => {
    requests({
      session: () => json({ canReadScorecard: true }),
      scorecard: () => json(scorecard),
      logout: () => json({}, 401),
    });
    render(<PilotApp />);
    expect(await screen.findByText('100.000 TL')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: 'Çıkış yap' }));
    expect(await screen.findByRole('heading', { name: 'Oturum aç' })).toBeDefined();
    expect(screen.queryByText('100.000 TL')).toBeNull();
  });

  it('returns to login when the scorecard request rejects the session', async () => {
    requests({
      session: () => json({ canReadScorecard: true }),
      scorecard: () => json({}, 401),
    });
    render(<PilotApp />);
    expect(await screen.findByText('Oturumunuz sona erdi. Yeniden giriş yapın.')).toBeDefined();
    expect(screen.queryByText('100.000 TL')).toBeNull();
  });

  it.each(['visibilitychange', 'pageshow'])('hides earlier amounts on %s while checking the session', async (event) => {
    let answer!: (response: Response) => void;
    const checked = new Promise<Response>((resolve) => { answer = resolve; });
    const session = vi.fn<() => Response | Promise<Response>>()
      .mockImplementationOnce(() => json({ canReadScorecard: true }))
      .mockImplementation(() => checked);
    requests({ session, scorecard: () => json(scorecard) });
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
    render(<PilotApp />);
    expect(await screen.findByText('100.000 TL')).toBeDefined();

    if (event === 'visibilitychange')
      fireEvent(document, new Event('visibilitychange'));
    else
      fireEvent(window, new PageTransitionEvent('pageshow', { persisted: true }));

    expect(screen.getByText('Oturum denetleniyor…')).toBeDefined();
    expect(screen.queryByText('100.000 TL')).toBeNull();
    await waitFor(() => expect(session).toHaveBeenCalledTimes(2));
    answer(json({}, 401));
    expect(await screen.findByText('Oturumunuz sona erdi. Yeniden giriş yapın.')).toBeDefined();
    expect(screen.queryByText('100.000 TL')).toBeNull();
  });

  it.each([204, 401])('keeps the login screen when an older session response arrives after logout (%s)', async (status) => {
    let finishSession!: (response: Response) => void;
    let finishLogout!: (response: Response) => void;
    const pendingSession = new Promise<Response>((resolve) => { finishSession = resolve; });
    const pendingLogout = new Promise<Response>((resolve) => { finishLogout = resolve; });
    const session = vi.fn<() => Response | Promise<Response>>()
      .mockImplementationOnce(() => json({ canReadScorecard: false }))
      .mockImplementation(() => pendingSession);
    const logout = vi.fn(() => pendingLogout);
    requests({ session, logout });
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
    render(<PilotApp />);

    fireEvent.click(await screen.findByRole('button', { name: 'Çıkış yap' }));
    await waitFor(() => expect(logout).toHaveBeenCalledTimes(1));
    fireEvent(document, new Event('visibilitychange'));
    await waitFor(() => expect(session).toHaveBeenCalledTimes(2));

    await act(async () => { finishLogout(new Response(null, { status })); });
    expect(await screen.findByRole('heading', { name: 'Oturum aç' })).toBeDefined();

    await act(async () => { finishSession(json({ canReadScorecard: false })); });
    expect(screen.getByRole('heading', { name: 'Oturum aç' })).toBeDefined();
    expect(screen.queryByRole('heading', { name: 'Karneye erişiminiz yok' })).toBeNull();
  });

  it('retries a failed scorecard load', async () => {
    const response = vi.fn()
      .mockImplementationOnce(() => json({ code: 'scorecard_data_unavailable' }, 503))
      .mockImplementation(() => json(scorecard));
    requests({ session: () => json({ canReadScorecard: true }), scorecard: response });
    render(<PilotApp />);
    expect(await screen.findByText('Karne yüklenemedi.')).toBeDefined();
    fireEvent.click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByText('25.000 TL')).toBeDefined();
  });

  it('supports a keyboard login and logout flow with labeled fields', async () => {
    requests({
      login: () => json({ canReadScorecard: true }),
      scorecard: () => json(scorecard),
      logout: () => new Response(null, { status: 204 }),
    });
    render(<PilotApp />);
    await fillLogin();
    const loginButton = screen.getByRole('button', { name: 'Giriş yap' });
    loginButton.focus();
    expect(document.activeElement).toBe(loginButton);
    fireEvent.submit(loginButton.closest('form')!);
    const logoutButton = await screen.findByRole('button', { name: 'Çıkış yap' });
    logoutButton.focus();
    expect(document.activeElement).toBe(logoutButton);
    fireEvent.click(logoutButton);
    expect(await screen.findByRole('heading', { name: 'Oturum aç' })).toBeDefined();
  });

  it.each([true, false])('submits password setup and handles an expired link (%s)', async (valid) => {
    requests({
      password: () => valid ? new Response(null, { status: 204 }) : json({ code: 'pilot_password_link_invalid' }, 400),
    });
    render(<PilotApp passwordLink={{ accountId: 'account', proof: 'example-proof' }} />);
    fireEvent.change(screen.getByLabelText('Yeni parola'), { target: { value: 'Example-12345!' } });
    fireEvent.click(screen.getByRole('button', { name: 'Parolayı kaydet' }));
    if (valid)
      expect(await screen.findByText('Parolanız kaydedildi.')).toBeDefined();
    else
      expect((await screen.findByRole('alert')).textContent).toContain('Bağlantı geçersiz veya süresi dolmuş');
  });
});
