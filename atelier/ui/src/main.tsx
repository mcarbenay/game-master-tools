import '@fontsource/atkinson-hyperlegible-next/400.css';
import '@fontsource/atkinson-hyperlegible-next/600.css';
import './style.css';
import { StrictMode, useEffect } from 'react';
import { createRoot } from 'react-dom/client';
import { Redirect, Route, Switch } from 'wouter';
import { CampaignPage } from './CampaignPage';
import { HomePage } from './HomePage';
import { campaigns, flushAll, hasUnsavedWork, refreshAll } from './stores';
import { isUploading } from './uploads';

function App() {
  useEffect(() => {
    refreshAll();
    const beforeLeaving = (event: BeforeUnloadEvent) => {
      void flushAll();
      if (hasUnsavedWork() || isUploading()) event.preventDefault();
    };
    window.addEventListener('focus', refreshAll);
    window.addEventListener('beforeunload', beforeLeaving);
    return () => {
      window.removeEventListener('focus', refreshAll);
      window.removeEventListener('beforeunload', beforeLeaving);
    };
  }, []);

  return (
    <Switch>
      <Route path="/">
        <HomePage campaigns={campaigns} />
      </Route>
      <Route path="/campagnes/:id/:section">
        {({ id, section }) => <CampaignPage key={id} id={id} section={section} />}
      </Route>
      <Route path="/campagnes/:id">{({ id }) => <Redirect to={`/campagnes/${id}/univers`} replace />}</Route>
      <Route>
        <Redirect to="/" replace />
      </Route>
    </Switch>
  );
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
);
