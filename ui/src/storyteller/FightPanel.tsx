import { useEffect, useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { Pawn, StateIcon } from '../people/Pawn';
import type { OpenMap } from '../table/types';
import { t } from '../i18n';

interface Props {
  map: OpenMap;
  send: Send;
  /** Opens a token, to change its states or its place. */
  onToken: (id: string) => void;
}

/** Who fights, in what order, and whose turn it is. */
export function FightPanel({ map, send, onToken }: Props) {
  const { fight, tokens } = map;
  const [sure, setSure] = useState(false);
  useEffect(() => setSure(false), [fight?.activeId]);

  if (!fight) {
    const ready = tokens.filter((token) => token.visible || token.player);
    return (
      <div className="vg-group">
        <button type="button" className="vg-button" disabled={tokens.length === 0} onClick={() => void send('StartFight', map.id, ready.map(({ id }) => id))}>
          {t`Commencer un combat`}
        </button>
      </div>
    );
  }

  const fighters = fight.fighters.flatMap((fighter) => {
    const token = tokens.find((one) => one.id === fighter.id);
    return token ? [{ ...fighter, token }] : [];
  });
  const others = tokens.filter((token) => fight.fighters.every((fighter) => fighter.id !== token.id));
  const waiting = fighters.filter((fighter) => fighter.initiative === null);
  const active = fighters.find((fighter) => fighter.id === fight.activeId);
  const begun = fight.round > 0;

  return (
    <section className="card map-panel" aria-label={t`Combat`}>
      <div className="zone-head">
        <h3 role="status">{!begun ? t`Combat : initiative` : active ? t`Round ${fight.round} : ${active.token.name}` : t`Round ${fight.round}`}</h3>
        <div className="actions">
          <button type="button" className="vg-button is-danger" onClick={() => (sure ? void send('EndFight', map.id) : setSure(true))}>
            {sure ? t`Oui, finir le combat` : t`Fin du combat`}
          </button>
          {begun && (
            <button type="button" className="vg-button" onClick={() => void send('PreviousTurn', map.id)}>
              {t`Précédent`}
            </button>
          )}
          <button type="button" className="vg-button is-primary" disabled={fighters.length === 0} onClick={() => void send('NextTurn', map.id)}>
            {begun ? t`Suivant` : t`Premier round`}
          </button>
        </div>
      </div>
      {fight.rolls && waiting.length > 0 && (
        <div className="actions">
          {waiting.some(({ token }) => token.player) && (
            <button type="button" className="vg-button" onClick={() => void send('AskInitiative', map.id)}>
              {t`Demander le jet aux joueurs`}
            </button>
          )}
          {waiting.some(({ token }) => !token.player) && (
            <button type="button" className="vg-button" onClick={() => void send('RollInitiative', map.id)}>
              {t`Lancer pour les autres`}
            </button>
          )}
        </div>
      )}
      <ol className="fighters">
        {fighters.map(({ id, initiative, bonus, token }) => (
          <li key={id} aria-current={id === fight.activeId ? 'true' : undefined}>
            <button type="button" className="vg-button fighter" onClick={() => onToken(id)}>
              <Pawn {...token} states={[]} />
              <span>
                {token.name}
                {!token.visible && <span className="vg-quiet"> {t`(invisible)`}</span>}
              </span>
              {token.states.map((state) => (
                <StateIcon key={state.id} state={state} />
              ))}
            </button>
            {fight.rolls && !token.player && initiative === null && (
              <NumberField label={t`Bonus`} name={token.name} value={bonus} onChange={(value) => void send('SetInitiativeBonus', map.id, id, value ?? 0)} />
            )}
            <NumberField label={t`Initiative`} name={token.name} value={initiative} onChange={(value) => void send('SetInitiative', map.id, id, value)} />
            <button
              type="button"
              className="vg-button is-icon"
              aria-label={t`Sortir ${token.name} du combat`}
              onClick={() => void send('RemoveFighter', map.id, id)}
            >
              ×
            </button>
          </li>
        ))}
      </ol>
      {others.length > 0 && (
        <div className="vg-group" role="group" aria-label={t`Ajouter au combat`}>
          {others.map((token) => (
            <button key={token.id} type="button" className="vg-button" onClick={() => void send('AddFighter', map.id, token.id)}>
              {t`Ajouter ${token.name}`}
            </button>
          ))}
        </div>
      )}
    </section>
  );
}

interface FieldProps {
  label: string;
  /** Whose number it is. */
  name: string;
  value: number | null;
  onChange: (value: number | null) => void;
}

/** Sent once it is typed: the order would change at each digit. */
function NumberField({ label, name, value, onChange }: FieldProps) {
  const [typed, setTyped] = useState(value?.toString() ?? '');
  useEffect(() => setTyped(value?.toString() ?? ''), [value]);

  const commit = () => {
    const next = typed.trim() === '' ? null : Math.round(Number(typed.replace('−', '-')));
    if (next !== null && !Number.isFinite(next)) return setTyped(value?.toString() ?? '');
    if (next !== value) onChange(next);
  };

  return (
    <label className="fighter-number">
      <span>{label}</span>
      <input
        className="vg-input"
        aria-label={t`${label} de ${name}`}
        value={typed}
        size={4}
        onChange={(event) => setTyped(event.target.value)}
        onBlur={commit}
        onKeyDown={(event) => {
          if (event.key === 'Enter') commit();
        }}
      />
    </label>
  );
}
