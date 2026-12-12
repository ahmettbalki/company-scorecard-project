import { useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Scorecard } from './Scorecard';
import { MonthlyTargets } from './MonthlyTargets';
import {
  fetchPilotScorecard, fetchSession, login, logout, PilotRequestError, setPilotPassword, type PilotSession,
} from './pilotClient';

type PasswordLink = { accountId: string; proof: string };
type Session =
  | { kind: 'loading' }
  | { kind: 'unavailable' }
  | { kind: 'anonymous'; notice?: string }
  | ({ kind: 'signed-in' } & PilotSession);

function Window({ children, action, wide }: { children: ReactNode; action?: ReactNode; wide?: boolean }) {
  return (
    <div className={wide ? 'scorecard-window target-window' : 'scorecard-window'}>
      <header className="scorecard-chrome">
        <span className="brand">ŞİRKET <span>KARNESİ</span></span>
        {action}
      </header>
      <main className="scorecard-body pilot-content">{children}</main>
    </div>
  );
}

function Login({ notice, onSignedIn }: {
  notice?: string; onSignedIn: (session: PilotSession) => void;
}) {
  const emailField = useRef<HTMLInputElement>(null);
  const passwordField = useRef<HTMLInputElement>(null);
  const [errors, setErrors] = useState({ email: '', password: '' });
  const [feedback, setFeedback] = useState('');
  const [pending, setPending] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const email = emailField.current!;
    const password = passwordField.current!;
    const nextErrors = {
      email: !email.value.trim() ? 'E-posta adresinizi girin.'
        : !email.validity.valid ? 'Geçerli bir e-posta adresi girin.' : '',
      password: !password.value ? 'Parolanızı girin.'
        : !password.validity.valid ? 'Parola çok uzun.' : '',
    };
    setErrors(nextErrors);
    setFeedback('');
    if (nextErrors.email || nextErrors.password) {
      (nextErrors.email ? email : password).focus();
      return;
    }

    setPending(true);
    try {
      onSignedIn(await login(email.value.trim(), password.value));
    } catch (error) {
      if (error instanceof PilotRequestError && error.code === 'pilot_login_invalid')
        setFeedback('E-posta veya parola hatalı.');
      else if (error instanceof PilotRequestError && error.status === 429)
        setFeedback('Çok fazla giriş denemesi yapıldı. Biraz sonra tekrar deneyin.');
      else
        setFeedback('Giriş şu anda yapılamıyor. Tekrar deneyin.');
    } finally {
      setPending(false);
    }
  }

  return (
    <Window>
      <h1>Oturum aç</h1>
      {notice && <p role="status">{notice}</p>}
      <form className="pilot-form" noValidate onSubmit={(event) => { void submit(event); }}>
        <label htmlFor="pilot-email">E-posta</label>
        <input id="pilot-email" ref={emailField} type="email" autoComplete="username" maxLength={256}
          aria-invalid={Boolean(errors.email)} aria-describedby={errors.email ? 'pilot-email-error' : undefined} />
        {errors.email && <p className="pilot-error" id="pilot-email-error">{errors.email}</p>}
        <label htmlFor="pilot-password">Parola</label>
        <input id="pilot-password" ref={passwordField} type="password" autoComplete="current-password" maxLength={256}
          aria-invalid={Boolean(errors.password)}
          aria-describedby={errors.password ? 'pilot-password-error' : undefined} />
        {errors.password && <p className="pilot-error" id="pilot-password-error">{errors.password}</p>}
        {feedback && <p className="pilot-error" role="alert">{feedback}</p>}
        {pending && <p role="status">Giriş yapılıyor…</p>}
        <button className="pilot-primary" type="submit" disabled={pending}>Giriş yap</button>
      </form>
    </Window>
  );
}

function PasswordSetup({ link, onDone }: { link: PasswordLink; onDone: () => void }) {
  const [error, setError] = useState('');
  const [pending, setPending] = useState(false);
  const [invalidLink, setInvalidLink] = useState(!link.accountId || !link.proof);
  const [done, setDone] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const password = String(new FormData(event.currentTarget).get('password') ?? '');
    setPending(true);
    setError('');
    try {
      await setPilotPassword(link.accountId, link.proof, password);
      setDone(true);
    } catch (failure) {
      if (failure instanceof PilotRequestError && failure.code === 'pilot_password_link_invalid')
        setInvalidLink(true);
      else if (failure instanceof PilotRequestError && failure.code === 'pilot_password_invalid')
        setError('En az 12 karakter, büyük ve küçük harf, rakam ve özel karakter kullanın.');
      else
        setError('Parola kaydedilemedi. Tekrar deneyin.');
    } finally {
      setPending(false);
    }
  }

  return (
    <Window>
      <h1>Parola belirle</h1>
      {done ? (
        <>
          <p role="status">Parolanız kaydedildi.</p>
          <button className="pilot-primary" type="button" onClick={onDone}>Oturum aç</button>
        </>
      ) : invalidLink ? (
        <p className="pilot-error" role="alert">Bağlantı geçersiz veya süresi dolmuş. Pilot sorumlunuzdan yeni bağlantı isteyin.</p>
      ) : (
        <form className="pilot-form" onSubmit={(event) => { void submit(event); }}>
          <label htmlFor="pilot-new-password">Yeni parola</label>
          <input id="pilot-new-password" name="password" type="password" autoComplete="new-password"
            minLength={12} maxLength={256} required aria-describedby="pilot-password-rules" />
          <p id="pilot-password-rules">En az 12 karakter, büyük ve küçük harf, rakam ve özel karakter kullanın.</p>
          {error && <p className="pilot-error" role="alert">{error}</p>}
          <button className="pilot-primary" type="submit" disabled={pending}>Parolayı kaydet</button>
        </form>
      )}
    </Window>
  );
}

export function PilotApp({ passwordLink, view = 'scorecard' }: {
  passwordLink?: PasswordLink; view?: 'scorecard' | 'targets';
}) {
  const [link, setLink] = useState(passwordLink);
  const [session, setSession] = useState<Session>({ kind: 'loading' });
  const [sessionCheck, setSessionCheck] = useState({ wasSignedIn: false, preserveTargets: false });
  const [targetSessionCheck, setTargetSessionCheck] = useState<'idle' | 'checking' | 'unavailable'>('idle');
  const pendingSessionRequest = useRef<AbortController | null>(null);
  const [signingOut, setSigningOut] = useState(false);
  const [logoutError, setLogoutError] = useState('');

  useEffect(() => {
    if (link) return;
    const controller = new AbortController();
    pendingSessionRequest.current = controller;
    void fetchSession(controller.signal).then(
      (data) => {
        if (controller.signal.aborted) return;
        setSession({ kind: 'signed-in', ...data });
        setTargetSessionCheck('idle');
      },
      (error: unknown) => {
        if (controller.signal.aborted) return;
        const expired = error instanceof PilotRequestError && error.status === 401;
        if (!expired && sessionCheck.preserveTargets) {
          setTargetSessionCheck('unavailable');
          return;
        }
        setTargetSessionCheck('idle');
        setSession(expired
          ? { kind: 'anonymous', notice: sessionCheck.wasSignedIn
            ? 'Oturumunuz sona erdi. Yeniden giriş yapın.' : undefined }
          : { kind: 'unavailable' });
      },
    );
    return () => {
      controller.abort();
      pendingSessionRequest.current = null;
    };
  }, [sessionCheck, link]);

  const recheckSession = useCallback((wasSignedIn: boolean, preserveTargets = false) => {
    pendingSessionRequest.current?.abort();
    if (!preserveTargets) setSession({ kind: 'loading' });
    setTargetSessionCheck(preserveTargets ? 'checking' : 'idle');
    setSessionCheck({ wasSignedIn, preserveTargets });
  }, []);

  const preserveTargets = view === 'targets' && session.kind === 'signed-in' && session.targetScope !== null;

  useEffect(() => {
    if (session.kind !== 'signed-in') return;

    const onVisibility = () => {
      if (document.visibilityState === 'visible') recheckSession(true, preserveTargets);
    };
    const onPageShow = (event: PageTransitionEvent) => {
      if (event.persisted) recheckSession(true, preserveTargets);
    };
    document.addEventListener('visibilitychange', onVisibility);
    window.addEventListener('pageshow', onPageShow);
    return () => {
      document.removeEventListener('visibilitychange', onVisibility);
      window.removeEventListener('pageshow', onPageShow);
    };
  }, [session.kind, preserveTargets, recheckSession]);

  const handleScorecardError = useCallback((error: unknown) => {
    if (!(error instanceof PilotRequestError)) return false;
    if (error.status === 401) {
      pendingSessionRequest.current?.abort();
      setTargetSessionCheck('idle');
      setSession({ kind: 'anonymous', notice: 'Oturumunuz sona erdi. Yeniden giriş yapın.' });
      return true;
    }
    if (error.status === 403) {
      setSession({ kind: 'signed-in', canReadScorecard: false, canManageTargets: false, targetScope: null });
      return true;
    }
    return false;
  }, []);

  const handleTargetError = useCallback((error: unknown) => {
    if (!(error instanceof PilotRequestError)) return false;
    if (error.status === 401) return handleScorecardError(error);
    if (error.status !== 403) return false;
    pendingSessionRequest.current?.abort();
    if (error.code === 'pilot_target_scope_changed') {
      recheckSession(true);
      return true;
    }
    setSession((current) => current.kind === 'signed-in'
      ? { ...current, canManageTargets: false, targetScope: null } : current);
    setTargetSessionCheck('idle');
    return true;
  }, [handleScorecardError, recheckSession]);

  async function signOut() {
    setSigningOut(true);
    setLogoutError('');
    try {
      await logout();
    } catch (error) {
      if (!(error instanceof PilotRequestError && error.status === 401)) {
        setLogoutError('Çıkış yapılamadı. Tekrar deneyin.');
        return;
      }
    } finally {
      setSigningOut(false);
    }
    pendingSessionRequest.current?.abort();
    setTargetSessionCheck('idle');
    setSession({ kind: 'anonymous' });
  }

  if (link)
    return <PasswordSetup link={link} onDone={() => {
      window.history.replaceState(null, '', '/karne');
      setLink(undefined);
    }} />;

  if (session.kind === 'loading')
    return <Window><p role="status">Oturum denetleniyor…</p></Window>;
  if (session.kind === 'unavailable')
    return (
      <Window>
        <p className="pilot-error" role="alert">Oturum denetlenemedi.</p>
        <button className="pilot-primary" type="button" onClick={() => recheckSession(sessionCheck.wasSignedIn)}>Tekrar dene</button>
      </Window>
    );
  if (session.kind === 'anonymous')
    return <Login notice={session.notice} onSignedIn={(capabilities) => {
      setSession({ kind: 'signed-in', ...capabilities });
    }} />;

  const signOutAction = (
    <div>
      <button className="pilot-signout" type="button" disabled={signingOut}
        onClick={() => { void signOut(); }}>Çıkış yap</button>
      {logoutError && <p role="alert">{logoutError}</p>}
    </div>
  );
  if (view === 'targets') {
    const targetActions = (
      <div className="target-navigation">
        {session.canReadScorecard && <a href="/karne">Karne</a>}
        {signOutAction}
      </div>
    );
    return session.targetScope !== null ? (
      <Window action={targetActions} wide>
        {targetSessionCheck === 'checking' && <p role="status">Oturum denetleniyor…</p>}
        {targetSessionCheck === 'unavailable' && (
          <>
            <p className="pilot-error" role="alert">Oturum denetlenemedi.</p>
            <button className="pilot-primary" type="button" onClick={() => recheckSession(true, true)}>Tekrar dene</button>
          </>
        )}
        <div hidden={targetSessionCheck !== 'idle'}>
          <MonthlyTargets key={session.targetScope} scope={session.targetScope} onAccessError={handleTargetError} />
        </div>
      </Window>
    ) : (
      <Window action={targetActions}>
        <h1>Hedeflere erişiminiz yok</h1>
        <p>Kurum hedeflerini kurum sahibi düzenleyebilir.</p>
      </Window>
    );
  }
  const scorecardActions = session.canManageTargets ? (
    <div className="target-navigation">
      <a href="/hedefler">Hedefler</a>
      {signOutAction}
    </div>
  ) : signOutAction;
  return session.canReadScorecard ? (
    <Scorecard loadScorecard={fetchPilotScorecard} onLoadError={handleScorecardError} headerAction={scorecardActions} />
  ) : (
    <Window action={signOutAction}>
      <h1>Karneye erişiminiz yok</h1>
      <p>Erişim için pilot sorumlunuzla iletişime geçin.</p>
    </Window>
  );
}
