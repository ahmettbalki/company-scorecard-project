import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { PilotApp } from './PilotApp';
import { Scorecard } from './Scorecard';
import './scorecard.css';
import './pilotAccess.css';
import './monthlyTargets.css';

const root = document.getElementById('root');
if (!root) throw new Error('Scorecard root is missing.');

const path = window.location.pathname.replace(/\/+$/, '').toLowerCase();
const isPasswordSetup = path === '/parola-belirle';
const fragment = new URLSearchParams(window.location.hash.slice(1));
const passwordLink = isPasswordSetup
  ? { accountId: fragment.get('account') ?? '', proof: fragment.get('proof') ?? '' }
  : undefined;
if (isPasswordSetup) window.history.replaceState(null, '', path);

createRoot(root).render(
  <StrictMode>
    {path === '/karne' || path === '/hedefler' || isPasswordSetup
      ? <PilotApp passwordLink={passwordLink} view={path === '/hedefler' ? 'targets' : 'scorecard'} />
      : <Scorecard />}
  </StrictMode>,
);
