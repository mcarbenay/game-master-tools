import { useState, type FormEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { StateIcon } from '../people/Pawn';
import type { TokenState } from '../people/types';
import type { OpenMap } from '../table/types';
import { t } from '../i18n';

interface Props {
  mapId: string;
  token: OpenMap['tokens'][number];
  /** All those that can be given. */
  states: TokenState[];
  /** Whether rounds are being counted. */
  fighting: boolean;
  send: Send;
  onDone: () => void;
}

/** What helps or hinders the one being held, and whether the players see them. */
export function TokenPanel({ mapId, token, states, fighting, send, onDone }: Props) {
  const [name, setName] = useState('');
  const has = (state: TokenState) => token.states.some((one) => one.id === state.id);

  const add = (good: boolean) => {
    if (!name.trim()) return;
    void send('AddState', mapId, token.id, name, good);
    setName('');
  };

  const group = (label: string, good: boolean) => (
    <div className="stack-tight">
      <h4 className="label">{label}</h4>
      <div className="vg-group" role="group" aria-label={label}>
        {states
          .filter((state) => state.good === good)
          .map((state) => (
            <span key={state.id} className="state-choice">
              <button
                type="button"
                className="vg-button"
                aria-pressed={has(state)}
                onClick={() => void send('SetState', mapId, token.id, state.id, !has(state))}
              >
                <StateIcon state={state} />
                {state.name}
              </button>
              {state.own && !has(state) && (
                <button type="button" className="vg-button" aria-label={t`Oublier l'état ${state.name}`} onClick={() => void send('RemoveState', state.id)}>
                  ×
                </button>
              )}
            </span>
          ))}
      </div>
    </div>
  );

  return (
    <section className="card map-panel" aria-label={t`Pion ${token.name}`}>
      <div className="zone-head">
        <h3>{token.name}</h3>
        <div className="actions">
          <button type="button" className="vg-button" aria-pressed={token.hidden} onClick={() => void send('HideOnMap', mapId, token.id, !token.hidden)}>
            {t`Caché aux joueurs`}
          </button>
          <button type="button" className="vg-button is-primary" onClick={onDone}>
            {t`Terminé`}
          </button>
        </div>
      </div>
      {group(t`Bonus`, true)}
      {group(t`Malus`, false)}
      {fighting && token.states.length > 0 && (
        <div className="state-limits">
          <h4 className="label">{t`Durée`}</h4>
          {token.states.map(({ id, name, left }) => (
            <label key={id}>
              <span>{name}</span>
              <select
                className="vg-input"
                value={left ?? ''}
                onChange={(event) => void send('LimitState', mapId, token.id, id, event.target.value ? Number(event.target.value) : null)}
              >
                <option value="">{t`Sans limite`}</option>
                {[...new Set([1, 2, 3, 4, 5, 6, 8, 10, ...(left ? [left] : [])])]
                  .sort((a, b) => a - b)
                  .map((rounds) => (
                    <option key={rounds} value={rounds}>
                      {rounds === 1 ? t`1 round` : t`${rounds} rounds`}
                    </option>
                  ))}
              </select>
            </label>
          ))}
        </div>
      )}
      <form className="actions" onSubmit={(event: FormEvent) => event.preventDefault()}>
        <input
          className="vg-input"
          value={name}
          maxLength={30}
          aria-label={t`Nom d'un autre état`}
          placeholder={t`Un autre état`}
          onChange={(event) => setName(event.target.value)}
        />
        <button type="button" className="vg-button" disabled={!name.trim()} onClick={() => add(true)}>
          {t`Ajouter en bonus`}
        </button>
        <button type="button" className="vg-button" disabled={!name.trim()} onClick={() => add(false)}>
          {t`Ajouter en malus`}
        </button>
      </form>
    </section>
  );
}
