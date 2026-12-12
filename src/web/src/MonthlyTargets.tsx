import { useEffect, useRef, useState, type FormEvent } from 'react';
import { fetchPilotTargets, PilotRequestError, savePilotTarget, type PilotTargetPeriod } from './pilotClient';

type LoadState = { kind: 'loading' } | { kind: 'error' } | { kind: 'ready'; data: PilotTargetPeriod };
type SaveState = 'idle' | 'saving' | 'saved' | 'error' | 'conflict' | 'unsupported-currency';
const amountMessage = 'Kurum para birimine uygun, sıfır veya pozitif bir hedef tutarı girin.';
const integerFormat = new Intl.NumberFormat('tr-TR');
const monthFormat = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric', timeZone: 'UTC' });

function formatAmount(value: string, minorUnits: number | null) {
  const [whole, fractional] = value.split('.');
  return integerFormat.format(BigInt(whole))
    + (fractional ? ',' + fractional.padEnd(minorUnits ?? 0, '0') : '');
}

function parseInput(text: string, minorUnits: number) {
  const value = text.trim();
  if (value.length > 24 || !/^(?:[0-9]+|[0-9]{1,3}(?:\.[0-9]{3})+)(?:,[0-9]+)?$/.test(value)) return null;
  const [whole, fractional = ''] = value.replaceAll('.', '').split(',');
  if (whole.length > 15 || fractional.length > minorUnits) return null;
  const amount = whole.replace(/^0+(?=[0-9])/, '');
  return fractional ? amount + '.' + fractional : amount;
}

function changeTimeFormatter(timeZone: string) {
  try {
    return new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeStyle: 'short', timeZone });
  } catch {
    return new Intl.DateTimeFormat('tr-TR', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'UTC' });
  }
}

export function MonthlyTargets({ scope, onAccessError }: { scope: string; onAccessError: (error: unknown) => boolean }) {
  const [period, setPeriod] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<LoadState>({ kind: 'loading' });
  const [saveState, setSaveState] = useState<SaveState>('idle');
  const [draft, setDraft] = useState('');
  const [fieldError, setFieldError] = useState('');
  const input = useRef<HTMLInputElement>(null);
  const loadRequest = useRef<AbortController | null>(null);
  const saveRequest = useRef<AbortController | null>(null);

  useEffect(() => {
    if (period === '') return;
    const controller = new AbortController();
    loadRequest.current = controller;
    void fetchPilotTargets(period, scope, controller.signal).then((data) => {
      if (controller.signal.aborted) return;
      setDraft(data.target === null ? '' : formatAmount(data.target, data.minorUnits));
      setState({ kind: 'ready', data });
    }, (error: unknown) => {
      if (!controller.signal.aborted && !onAccessError(error)) setState({ kind: 'error' });
    });
    return () => controller.abort();
  }, [period, attempt, scope, onAccessError]);

  useEffect(() => () => saveRequest.current?.abort(), []);

  const data = state.kind === 'ready' ? state.data : null;
  const selectedPeriod = period ?? data?.period ?? '';
  const invalidPeriod = period === '';
  const currencyLabel = data?.currency === 'TRY' ? 'TL' : data?.currency;
  const changes = data ? changeTimeFormatter(data.timeZone) : null;

  function resetLoad() {
    loadRequest.current?.abort();
    setState({ kind: 'loading' });
    setFieldError('');
  }

  function reload(nextPeriod = period) {
    resetLoad();
    setPeriod(nextPeriod);
    setAttempt((previous) => previous + 1);
  }

  function showAmountError() {
    setFieldError(draft.trim() === '' ? 'Hedef tutarını girin.' : amountMessage);
    input.current?.focus();
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!data || data.minorUnits === null || saveRequest.current
      || saveState === 'conflict' || saveState === 'unsupported-currency') return;

    setFieldError('');
    setSaveState('idle');
    const amount = parseInput(draft, data.minorUnits);
    if (amount === null) {
      showAmountError();
      return;
    }

    const controller = new AbortController();
    saveRequest.current = controller;
    setSaveState('saving');
    try {
      await savePilotTarget(data.period, amount, data.revision, scope, controller.signal);
      if (controller.signal.aborted) return;
      setSaveState('saved');
      reload(data.period);
    } catch (error) {
      if (controller.signal.aborted || onAccessError(error)) return;
      if (error instanceof PilotRequestError && error.code === 'pilot_target_conflict') {
        setSaveState('conflict');
      } else if (error instanceof PilotRequestError && error.code === 'pilot_target_currency_unsupported') {
        setSaveState('unsupported-currency');
      } else if (error instanceof PilotRequestError && error.code === 'pilot_target_amount_invalid') {
        setSaveState('idle');
        showAmountError();
      } else {
        setSaveState('error');
      }
    } finally {
      saveRequest.current = null;
    }
  }

  function money(amount: string | null, empty: string) {
    return amount === null ? empty : formatAmount(amount, data?.minorUnits ?? null) + ' ' + currencyLabel;
  }

  const comparisonMonth = data?.period.startsWith('0001-') || !data ? null
    : monthFormat.format(new Date((Number(data.period.slice(0, 4)) - 1).toString().padStart(4, '0')
      + data.period.slice(4) + '-01T00:00:00Z'));

  return (
    <section className="monthly-targets" aria-labelledby="targets-heading">
      <div className="target-heading">
        <div>
          <h1 id="targets-heading">Aylık gelir hedefleri</h1>
          {data && <p>{data.organization}</p>}
        </div>
        <div className="target-period">
          <label htmlFor="target-period">Dönem</label>
          <input id="target-period" type="month" min="0001-01" max="9999-12" required
            value={selectedPeriod} disabled={saveState === 'saving'}
            aria-invalid={invalidPeriod} aria-describedby={invalidPeriod ? 'target-period-error' : undefined}
            onChange={(event) => {
              resetLoad();
              setSaveState('idle');
              setPeriod(event.currentTarget.validity.valid ? event.currentTarget.value : '');
            }} />
        </div>
      </div>

      {invalidPeriod && <p id="target-period-error" className="pilot-error" role="alert">Geçerli bir ay seçin.</p>}
      {saveState === 'saved' && <p role="status">Hedef kaydedildi.</p>}
      {!invalidPeriod && state.kind === 'loading' && <p role="status">Hedef yükleniyor…</p>}
      {state.kind === 'error' && (
        <div className="target-panel">
          <p className="pilot-error" role="alert">Hedef yüklenemedi.</p>
          <button type="button" onClick={() => reload()}>Tekrar dene</button>
        </div>
      )}
      {data && (
        <>
          <div className="target-panel">
            <dl className="target-facts">
              <div><dt>Kayıtlı hedef</dt><dd>{money(data.target, 'Hedef tanımlanmamış')}</dd></div>
              <div>
                <dt>{comparisonMonth ? comparisonMonth + ' tahsilatı' : 'Önceki yılın tahsilatı'}</dt>
                <dd>{money(data.previousYearCollected, 'Tahsilat kaydı yok')}</dd>
              </div>
            </dl>
            {data.minorUnits === null ? (
              <p className="pilot-error" role="alert">Kurumun para birimi için hedef tutarı doğrulanamıyor.</p>
            ) : (
              <form className="target-form" noValidate onSubmit={(event) => { void submit(event); }}>
                <label htmlFor="target-amount">Aylık hedef ({currencyLabel})</label>
                <div className="target-form-row">
                  <input id="target-amount" ref={input} inputMode="decimal" value={draft}
                    disabled={saveState === 'saving'}
                    aria-invalid={Boolean(fieldError)} aria-describedby={fieldError ? 'target-amount-error' : undefined}
                    onChange={(event) => {
                      setDraft(event.currentTarget.value);
                      setFieldError('');
                      if (saveState !== 'conflict' && saveState !== 'unsupported-currency') setSaveState('idle');
                    }} />
                  <button type="submit" className="pilot-primary"
                    disabled={saveState === 'saving' || saveState === 'conflict' || saveState === 'unsupported-currency'}>
                    Kaydet
                  </button>
                </div>
                {fieldError && <p id="target-amount-error" className="pilot-error" role="alert">{fieldError}</p>}
                {saveState === 'saving' && <p role="status">Kaydediliyor…</p>}
                {saveState === 'error' && <p className="pilot-error" role="alert">Hedef kaydedilemedi. Tekrar deneyin.</p>}
                {saveState === 'unsupported-currency' && (
                  <p className="pilot-error" role="alert">Kurumun para birimi için hedef tutarı doğrulanamıyor.</p>
                )}
                {saveState === 'conflict' && (
                  <div>
                    <p className="pilot-error" role="alert">Bu hedef başka bir oturumda değişti.</p>
                    <button type="button" onClick={() => { setSaveState('idle'); reload(data.period); }}>
                      Güncel hedefi yükle
                    </button>
                  </div>
                )}
              </form>
            )}
          </div>
          <section className="target-panel" aria-labelledby="target-history-heading">
            <h2 id="target-history-heading">Değişiklik geçmişi</h2>
            {data.history.length === 0 ? <p>Henüz değişiklik kaydı yok.</p> : (
              <div className="target-history">
                <table aria-labelledby="target-history-heading">
                  <thead>
                    <tr>
                      <th scope="col">Zaman</th><th scope="col">İşlemi yapan</th>
                      <th scope="col" className="target-money">Önceki hedef</th><th scope="col" className="target-money">Yeni hedef</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.history.map((entry, index) => (
                      <tr key={data.period + ':' + index}>
                        <td><time dateTime={entry.changedAt}>{changes?.format(new Date(entry.changedAt))}</time></td>
                        <td>{entry.actor}</td>
                        <td className="target-money">{money(entry.previousAmount, 'Tanımlanmamış')}</td>
                        <td className="target-money">{money(entry.amount, 'Tanımlanmamış')}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </>
      )}
    </section>
  );
}
