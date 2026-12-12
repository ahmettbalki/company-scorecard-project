import { parseScorecard } from './scorecardClient';

export interface PilotSession {
  canReadScorecard: boolean;
  canManageTargets: boolean;
  targetScope: string | null;
}

export interface TargetHistoryEntry {
  previousAmount: string | null;
  amount: string;
  actor: string;
  changedAt: string;
}

export interface PilotTargetPeriod {
  organization: string;
  period: string;
  currency: string;
  timeZone: string;
  minorUnits: number | null;
  target: string | null;
  revision: string | null;
  previousYearCollected: string | null;
  history: TargetHistoryEntry[];
}

export class PilotRequestError extends Error {
  constructor(readonly status: number, readonly code?: string) {
    super(code ?? 'pilot_request_failed');
  }
}

async function check(response: Response) {
  if (response.ok) return response;
  const problem: unknown = await response.json().catch(() => null);
  const code = problem && typeof problem === 'object' && 'code' in problem && typeof problem.code === 'string'
    ? problem.code : undefined;
  throw new PilotRequestError(response.status, code);
}

async function get(action: string, signal?: AbortSignal, headers?: Record<string, string>) {
  const response = await check(await fetch('/api/pilot/' + action, { signal, headers, cache: 'no-store' }));
  return response.json() as Promise<unknown>;
}

async function write(action: string, payload?: object, method: 'POST' | 'PUT' = 'POST',
  signal?: AbortSignal, headers?: Record<string, string>) {
  const csrf = await get('csrf', signal);
  if (!csrf || typeof csrf !== 'object' || !('token' in csrf) || typeof csrf.token !== 'string')
    throw new Error('Pilot request token is unavailable.');
  return check(await fetch('/api/pilot/' + action, {
    method,
    signal,
    cache: 'no-store',
    headers: { ...headers, 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.token },
    body: JSON.stringify(payload ?? {}),
  }));
}

function readSession(data: unknown): PilotSession {
  if (data && typeof data === 'object' && 'canReadScorecard' in data
      && typeof data.canReadScorecard === 'boolean') {
    const scope = 'targetScope' in data && typeof data.targetScope === 'string' && data.targetScope.length > 0
      && 'canManageTargets' in data && data.canManageTargets === true ? data.targetScope : null;
    return {
      canReadScorecard: data.canReadScorecard,
      canManageTargets: scope !== null,
      targetScope: scope,
    };
  }
  throw new Error('Pilot session response is invalid.');
}

export async function fetchSession(signal: AbortSignal) {
  return readSession(await get('session', signal));
}

export async function login(email: string, password: string) {
  return readSession(await (await write('login', { email, password })).json());
}

export async function logout() {
  await write('logout');
}

export async function setPilotPassword(accountId: string, proof: string, password: string) {
  await write('password', { accountId, proof, password });
}

export async function fetchPilotScorecard(signal: AbortSignal) {
  const data = await get('scorecard', signal);
  if (data && typeof data === 'object' && 'organization' in data && 'scorecard' in data
      && typeof data.organization === 'string')
    return { ...parseScorecard(data.scorecard), organization: data.organization };
  throw new Error('Pilot scorecard response is invalid.');
}

const decimal = /^[0-9]+(?:\.[0-9]+)?$/;

function isDecimal(value: unknown): value is string {
  return typeof value === 'string' && decimal.test(value);
}

function isHistoryEntry(value: unknown): value is TargetHistoryEntry {
  if (!value || typeof value !== 'object') return false;
  const entry = value as Record<string, unknown>;
  return (entry.previousAmount === null || isDecimal(entry.previousAmount))
    && isDecimal(entry.amount)
    && typeof entry.actor === 'string'
    && typeof entry.changedAt === 'string' && Number.isFinite(Date.parse(entry.changedAt));
}

export async function fetchPilotTargets(period: string | null, scope: string, signal: AbortSignal): Promise<PilotTargetPeriod> {
  const action = period === null ? 'targets' : 'targets?period=' + encodeURIComponent(period);
  const data = await get(action, signal, { 'X-Pilot-Target-Scope': scope });
  if (!data || typeof data !== 'object') throw new Error('Pilot target response is invalid.');
  const response = data as Record<string, unknown>;
  if (typeof response.organization !== 'string'
    || typeof response.period !== 'string' || !/^\d{4}-(0[1-9]|1[0-2])$/.test(response.period)
    || (period !== null && response.period !== period)
    || typeof response.currency !== 'string' || !/^[A-Z]{3}$/.test(response.currency)
    || typeof response.timeZone !== 'string'
    || (response.minorUnits !== null && (typeof response.minorUnits !== 'number'
      || !Number.isInteger(response.minorUnits) || response.minorUnits < 0 || response.minorUnits > 4))
    || !(response.target === null && response.revision === null
      || isDecimal(response.target) && typeof response.revision === 'string' && /^[1-9][0-9]*$/.test(response.revision))
    || (response.previousYearCollected !== null && !isDecimal(response.previousYearCollected))
    || !Array.isArray(response.history) || !response.history.every(isHistoryEntry))
    throw new Error('Pilot target response is invalid.');
  return data as PilotTargetPeriod;
}

export async function savePilotTarget(period: string, amount: string, expectedRevision: string | null,
  scope: string, signal: AbortSignal) {
  await write('targets/' + encodeURIComponent(period), { amount, expectedRevision }, 'PUT', signal,
    { 'X-Pilot-Target-Scope': scope });
}
