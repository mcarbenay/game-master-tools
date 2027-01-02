import { useState, type FormEvent } from 'react';
import type { Send } from '../ambiance/useRemote';
import { StateIcon } from '../people/Pawn';
import type { TokenState } from '../people/types';
import { t } from '../i18n';
import { NumberSteps } from './NumberSteps';

const MAX_COUNT = 999;

/** What a character carries, to be read. */
export const StatesCarried = ({ states }: { states: TokenState[] }) => (
  <ul className="states-carried" aria-label={t`Altérations`}>
    {states.map((state) => (
      <li key={state.id} className={state.good ? 'is-good' : 'is-bad'}>
        <StateIcon state={{ ...state, count: undefined }} />
        {state.name}
        {state.count !== undefined && <strong>{state.count}</strong>}
      </li>
    ))}
  </ul>
);

interface ChoicesProps {
  /** All those that can be given. */
  states: TokenState[];
  carried: TokenState[];
  onGive: (id: string, on: boolean) => void;
  onAdd: (name: string, good: boolean) => void;
  onForget: (id: string) => void;
}

/** Everything that may help or hinder someone, and what the game master makes up. */
export function StateChoices({ states, carried, onGive, onAdd, onForget }: ChoicesProps) {
  const [name, setName] = useState('');
  const has = (state: TokenState) => carried.some((one) => one.id === state.id);

  const add = (good: boolean) => {
    if (!name.trim()) return;
    onAdd(name, good);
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
              <button type="button" className="vg-button" aria-pressed={has(state)} onClick={() => onGive(state.id, !has(state))}>
                <StateIcon state={state} />
                {state.name}
              </button>
              {state.own && !has(state) && (
                <button type="button" className="vg-button" aria-label={t`Oublier l'état ${state.name}`} onClick={() => onForget(state.id)}>
                  ×
                </button>
              )}
            </span>
          ))}
      </div>
    </div>
  );

  return (
    <>
      {group(t`Bonus`, true)}
      {group(t`Malus`, false)}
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
    </>
  );
}

interface EditorProps {
  characterId: string;
  carried: TokenState[];
  states: TokenState[];
  send: Send;
}

/** For the game master: what lasts on a character until it is taken away, each with a counter if needed. */
export function StatesEditor({ characterId, carried, states, send }: EditorProps) {
  const [choosing, setChoosing] = useState(false);
  const count = (id: string, value: number | null) => void send('CountState', characterId, id, value);

  return (
    <section className="stack-tight" aria-label={t`Altérations`}>
      <h3 className="label">{t`Altérations`}</h3>
      {carried.length > 0 && (
        <ul className="states-edited">
          {carried.map((state) => (
            <li key={state.id}>
              <StateIcon state={{ ...state, count: undefined }} />
              <span>{state.name}</span>
              {state.count === undefined ? (
                <button type="button" className="vg-link" aria-label={t`Compter ${state.name}`} onClick={() => count(state.id, 1)}>
                  {t`Ajouter un compteur`}
                </button>
              ) : (
                <>
                  <NumberSteps label={state.name} value={state.count} min={0} max={MAX_COUNT} onChange={(value) => count(state.id, value)} />
                  <button type="button" className="vg-link" aria-label={t`Ne plus compter ${state.name}`} onClick={() => count(state.id, null)}>
                    {t`Sans compteur`}
                  </button>
                </>
              )}
              <button
                type="button"
                className="vg-button is-icon"
                aria-label={t`Retirer ${state.name}`}
                onClick={() => void send('SetCharacterState', characterId, state.id, false)}
              >
                ×
              </button>
            </li>
          ))}
        </ul>
      )}
      <div className="actions">
        <button type="button" className="vg-button" aria-expanded={choosing} onClick={() => setChoosing(!choosing)}>
          {choosing ? t`Masquer la liste` : t`Ajouter une altération`}
        </button>
      </div>
      {choosing && (
        <StateChoices
          states={states}
          carried={carried}
          onGive={(id, on) => void send('SetCharacterState', characterId, id, on)}
          onAdd={(name, good) => void send('AddCharacterState', characterId, name, good)}
          onForget={(id) => void send('RemoveState', id)}
        />
      )}
    </section>
  );
}
