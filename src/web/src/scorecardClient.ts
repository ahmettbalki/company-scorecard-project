export interface ScorecardData {
  period: string;
  organization?: string;
  currency: string;
  target: string | null;
  collected: string;
  progressPercent: string | null;
}

const decimal = /^\d+(?:\.\d+)?$/;
const defaultFailure = 'Karne yüklenemedi.';
const problemMessages = new Map([
  ['scorecard_data_unavailable', 'Karne yüklenemedi.'],
]);

class ScorecardRequestError extends Error {
  constructor(readonly code: string | undefined) {
    super(problemMessages.get(code ?? '') ?? defaultFailure);
  }
}

export function scorecardErrorMessage(error: unknown): string {
  return error instanceof ScorecardRequestError ? error.message : defaultFailure;
}

function isDecimal(value: unknown): value is string {
  return typeof value === 'string' && decimal.test(value);
}

function isScorecardData(value: unknown): value is ScorecardData {
  if (!value || typeof value !== 'object') return false;
  const data = value as Record<string, unknown>;

  return typeof data.period === 'string' && /^\d{4}-(0[1-9]|1[0-2])$/.test(data.period)
    && typeof data.currency === 'string' && /^[A-Z]{3}$/.test(data.currency)
    && (data.target === null || isDecimal(data.target))
    && isDecimal(data.collected)
    && (data.progressPercent === null || isDecimal(data.progressPercent));
}

export async function fetchScorecard(signal: AbortSignal): Promise<ScorecardData> {
  const response = await fetch('/api/demo/scorecard', { signal });
  if (!response.ok) {
    const problem: unknown = await response.json().catch(() => null);
    const code = problem && typeof problem === 'object' && 'code' in problem && typeof problem.code === 'string'
      ? problem.code
      : undefined;
    throw new ScorecardRequestError(code);
  }

  return parseScorecard(await response.json());
}

export function parseScorecard(data: unknown): ScorecardData {
  if (!isScorecardData(data)) throw new Error('The scorecard response is invalid.');
  return data;
}
