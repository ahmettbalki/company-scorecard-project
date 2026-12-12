import { parseScorecard } from './scorecardClient';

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

async function get(action: string, signal?: AbortSignal) {
  const response = await check(await fetch('/api/pilot/' + action, { signal, cache: 'no-store' }));
  return response.json() as Promise<unknown>;
}

async function post(action: string, payload?: object) {
  const csrf = await get('csrf');
  if (!csrf || typeof csrf !== 'object' || !('token' in csrf) || typeof csrf.token !== 'string')
    throw new Error('Pilot request token is unavailable.');
  return check(await fetch('/api/pilot/' + action, {
    method: 'POST',
    cache: 'no-store',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': csrf.token },
    body: JSON.stringify(payload ?? {}),
  }));
}

function readSession(data: unknown) {
  if (data && typeof data === 'object' && 'canReadScorecard' in data
      && typeof data.canReadScorecard === 'boolean')
    return { canReadScorecard: data.canReadScorecard };
  throw new Error('Pilot session response is invalid.');
}

export async function fetchSession(signal: AbortSignal) {
  return readSession(await get('session', signal));
}

export async function login(email: string, password: string) {
  return readSession(await (await post('login', { email, password })).json());
}

export async function logout() {
  await post('logout');
}

export async function setPilotPassword(accountId: string, proof: string, password: string) {
  await post('password', { accountId, proof, password });
}

export async function fetchPilotScorecard(signal: AbortSignal) {
  const data = await get('scorecard', signal);
  if (data && typeof data === 'object' && 'organization' in data && 'scorecard' in data
      && typeof data.organization === 'string')
    return { ...parseScorecard(data.scorecard), organization: data.organization };
  throw new Error('Pilot scorecard response is invalid.');
}
