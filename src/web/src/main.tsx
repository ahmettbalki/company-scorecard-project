import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { Scorecard } from './Scorecard';
import './scorecard.css';

const root = document.getElementById('root');
if (!root) throw new Error('Scorecard root is missing.');

createRoot(root).render(
  <StrictMode>
    <Scorecard />
  </StrictMode>,
);
