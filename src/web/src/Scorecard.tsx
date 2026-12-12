import { useEffect, useState, type ReactNode } from 'react';
import { fetchScorecard, scorecardErrorMessage, type ScorecardData } from './scorecardClient';

type ViewState = { kind: 'loading' } | { kind: 'error'; message: string } | { kind: 'ready'; data: ScorecardData };

const integerFormat = new Intl.NumberFormat('tr-TR');
const monthFormat = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric', timeZone: 'UTC' });

function formatMoney(amount: string, currency: string) {
  const [whole, fractional] = amount.split('.');
  const fraction = fractional ? `,${fractional}` : '';
  return `${integerFormat.format(BigInt(whole))}${fraction} ${currency === 'TRY' ? 'TL' : currency}`;
}

function Progress({ percent }: { percent: string }) {
  const text = `%${percent.replace('.', ',')} gerçekleşti`;
  const fill = Math.min(Number(percent), 100);

  return (
    <div>
      <p className="progress-label">{text}</p>
      <div
        className="progress-track" role="progressbar" aria-label="Gelir hedefine ilerleme"
        aria-valuemin={0} aria-valuemax={100} aria-valuenow={fill} aria-valuetext={text}
      >
        <span style={{ width: `${fill}%` }} />
      </div>
    </div>
  );
}

function Figures({ data }: { data: ScorecardData }) {
  return (
    <>
      <dl className="metrics">
        <div>
          <dt>Hedef</dt>
          <dd className={data.target === null ? 'missing-target' : undefined}>
            {data.target === null ? 'Hedef tanımlanmamış' : formatMoney(data.target, data.currency)}
          </dd>
        </div>
        <div>
          <dt>Tahsil edilen</dt>
          <dd>{formatMoney(data.collected, data.currency)}</dd>
        </div>
      </dl>
      {data.progressPercent !== null && <Progress percent={data.progressPercent} />}
    </>
  );
}

export function Scorecard({ loadScorecard = fetchScorecard, onLoadError, headerAction }: {
  loadScorecard?: typeof fetchScorecard;
  onLoadError?: (error: unknown) => boolean;
  headerAction?: ReactNode;
} = {}) {
  const [state, setState] = useState<ViewState>({ kind: 'loading' });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void loadScorecard(controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) setState({ kind: 'ready', data });
      },
      (error: unknown) => {
        if (!controller.signal.aborted && !onLoadError?.(error))
          setState({ kind: 'error', message: scorecardErrorMessage(error) });
      },
    );
    return () => controller.abort();
  }, [attempt, loadScorecard, onLoadError]);

  const period = state.kind === 'ready' ? state.data.period : loadScorecard === fetchScorecard ? '2026-12' : null;
  const organization = state.kind === 'ready' ? state.data.organization : undefined;

  return (
    <div className="scorecard-window">
      <header className="scorecard-chrome">
        <span className="brand">ŞİRKET <span>KARNESİ</span></span>
        {organization && <span className="pilot-organization">{organization}</span>}
        {period && <span className="period">
          {monthFormat.format(new Date(period + '-01T00:00:00Z'))}
        </span>}
        {headerAction}
      </header>
      <main className="scorecard-body">
        <h1>Aylık karne</h1>
        <section className="scorecard-card" aria-labelledby="income-heading" aria-live="polite">
          <h2 id="income-heading">Gelir hedefi ve gerçekleşme</h2>
          {state.kind === 'ready' && <Figures data={state.data} />}
          {state.kind === 'loading' && <p className="status" role="status">Karne yükleniyor…</p>}
          {state.kind === 'error' && (
            <div>
              <p className="status" role="alert">{state.message}</p>
              <button type="button" onClick={() => {
                setState({ kind: 'loading' });
                setAttempt((previous) => previous + 1);
              }}>
                Tekrar dene
              </button>
            </div>
          )}
        </section>
      </main>
    </div>
  );
}
