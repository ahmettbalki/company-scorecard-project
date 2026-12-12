import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Scorecard } from './Scorecard';
import { fetchScorecard, type ScorecardData } from './scorecardClient';

const december: ScorecardData = {
  period: '2026-12',
  currency: 'TRY',
  target: '100000',
  collected: '25000',
  progressPercent: '25',
};

function successfulResponse(data = december) {
  return new Response(JSON.stringify(data));
}

function renderScorecard(fetchMock: ReturnType<typeof vi.fn>) {
  vi.stubGlobal('fetch', fetchMock);
  render(<Scorecard />);
}

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe('scorecard', () => {
  it('shows zero collection with an existing target', async () => {
    renderScorecard(vi.fn().mockResolvedValue(successfulResponse({
      ...december, collected: '0', progressPercent: '0',
    })));

    expect(await screen.findByText('0 TL')).toBeDefined();
    expect(screen.getByRole('progressbar').getAttribute('aria-valuetext')).toBe('%0 gerçekleşti');
  });

  it.each([
    [null, 'Hedef tanımlanmamış'],
    ['0', '0 TL'],
  ])('omits progress without a positive target (%s)', async (target, targetLabel) => {
    renderScorecard(vi.fn().mockResolvedValue(successfulResponse({
      ...december, target, progressPercent: null,
    })));

    expect(await screen.findByText(targetLabel)).toBeDefined();
    expect(screen.getByText('25.000 TL')).toBeDefined();
    expect(screen.queryByRole('progressbar')).toBeNull();
  });

  it('caps the bar but preserves the ratio', async () => {
    renderScorecard(vi.fn().mockResolvedValue(successfulResponse({
      ...december, collected: '125550', progressPercent: '125.6',
    })));

    const progress = await screen.findByRole('progressbar');
    expect(progress.getAttribute('aria-valuetext')).toBe('%125,6 gerçekleşti');
    expect(progress.getAttribute('aria-valuenow')).toBe('100');
  });

  it('shows loading without placeholder amounts', async () => {
    renderScorecard(vi.fn().mockImplementation(() => new Promise(() => {})));

    expect(screen.getByRole('status').textContent).toContain('Karne yükleniyor');
    expect(screen.queryByText('0 TL')).toBeNull();
    expect(screen.queryByRole('progressbar')).toBeNull();
  });

  it('shows a recoverable error and retries', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(null, { status: 503 }))
      .mockResolvedValueOnce(successfulResponse());
    renderScorecard(fetchMock);

    expect((await screen.findByRole('alert')).textContent).toBe('Karne yüklenemedi.');
    fireEvent.click(screen.getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByText('25.000 TL')).toBeDefined();
    expect(screen.queryByRole('alert')).toBeNull();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it('maps the stable API failure code to the Turkish alert', async () => {
    const code = 'scorecard_data_unavailable';
    const fetchMock = vi.fn().mockImplementation(() => Promise.resolve(new Response(
      JSON.stringify({ code, title: 'Scorecard data is unavailable.' }), { status: 503 },
    )));
    renderScorecard(fetchMock);

    await expect(fetchScorecard(new AbortController().signal))
      .rejects.toMatchObject({ code, message: 'Karne yüklenemedi.' });
    expect((await screen.findByRole('alert')).textContent).toBe('Karne yüklenemedi.');
    expect(screen.queryByText('Scorecard data is unavailable.')).toBeNull();
  });
});
