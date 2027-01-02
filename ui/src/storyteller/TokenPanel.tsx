import type { Send } from '../ambiance/useRemote';
import { StateChoices } from '../characters/States';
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
      <StateChoices
        states={states}
        carried={token.states}
        onGive={(id, on) => void send('SetState', mapId, token.id, id, on)}
        onAdd={(name, good) => void send('AddState', mapId, token.id, name, good)}
        onForget={(id) => void send('RemoveState', id)}
      />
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
    </section>
  );
}
