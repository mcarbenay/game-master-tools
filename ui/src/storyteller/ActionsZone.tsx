import { useState } from 'react';
import type { Send } from '../ambiance/useRemote';
import { NumberSteps } from '../characters/NumberSteps';
import type { CharactersState, DiceMethod, SystemPack } from '../characters/types';
import { say } from '../characters/useSystem';
import { t } from '../i18n';
import { JournalView } from '../teams/JournalView';
import { NoteForm } from '../teams/NoteForm';
import { teamJournal } from '../teams/api';
import { NoSystem } from './CharactersZone';

interface Props {
  characters: CharactersState;
  system: SystemPack | null;
  send: Send;
}

interface ZoneProps extends Props {
  /** The game master, who wrote some of the notes. */
  me: string | undefined;
  /** The note is what they came for. */
  noting: boolean;
}

/** What the game master asks for and throws, and everything that was rolled. */
export function ActionsZone({ characters, system, send, me, noting }: ZoneProps) {
  const { teamId, journalVersion } = characters;
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Actions`}</h2>
      {!characters.system && <NoSystem />}
      <div className="zone-columns">
        {system && (
          <div className="stack">
            <AskRoll characters={characters} system={system} send={send} />
            <SecretRoll system={system} send={send} />
          </div>
        )}
        <div className="stack">
          <fieldset className="stack" disabled>
            <h3>{t`Compteurs de la table`}</h3>
            <div className="input-row">
              <input className="vg-input" aria-label={t`Nom du nouveau compteur`} placeholder={t`Nouveau compteur`} />
              <button type="button" className="vg-button">
                {t`Ajouter`}
              </button>
            </div>
          </fieldset>
          {teamId && (
            <>
              <h3>{t`Journal`}</h3>
              <NoteForm key={String(noting)} withSecret autoFocus={noting} onSave={(text, secret) => send('WriteNote', text, secret)} />
              <JournalView
                address={teamJournal(teamId)}
                version={journalVersion}
                me={me}
                isGameMaster
                onChangeNote={(id, text) => send('ChangeNote', id, text)}
                onRemoveNote={(id) => send('RemoveNote', id)}
              />
            </>
          )}
        </div>
      </div>
    </section>
  );
}

function AskRoll({ characters: { sheets }, system, send }: Props & { system: SystemPack }) {
  const [rollId, setRollId] = useState(system.rolls[0]?.id ?? '');
  const roll = system.rolls.find((one) => one.id === rollId);
  const dice = roll && system.dice[roll.dice];
  const [difficulty, setDifficulty] = useState<Record<DiceMethod['method'], number>>({ sum: 9, under: 0, pool: 2 });
  const [hidden, setHidden] = useState(false);
  const [chosen, setChosen] = useState<string[]>([]);
  const present = chosen.filter((id) => sheets.some((sheet) => sheet.id === id));
  const waiting = sheets.filter((sheet) => sheet.ask);

  if (!roll || !dice) return null;
  const change = (value: number) => setDifficulty({ ...difficulty, [dice.method]: value });

  return (
    <>
      <h3>{t`Demander un jet`}</h3>
      <select className="vg-input" aria-label={t`Jet demandé`} value={rollId} onChange={(event) => setRollId(event.target.value)}>
        {system.rolls.map((one) => (
          <option key={one.id} value={one.id}>
            {say(one.name)}
          </option>
        ))}
      </select>
      <div className="gauge-line">
        <span>{dice.method === 'pool' ? t`Succès à obtenir` : t`Difficulté`}</span>
        {dice.method === 'under' ? (
          <select
            className="vg-input"
            aria-label={t`Difficulté`}
            value={difficulty.under}
            onChange={(event) => change(Number(event.target.value))}
          >
            {(dice.levels ?? []).map((level, index) => (
              <option key={index} value={index}>
                {say(level.name)}
              </option>
            ))}
          </select>
        ) : (
          <NumberSteps label={t`Difficulté`} value={difficulty[dice.method]} min={0} max={999} onChange={change} />
        )}
      </div>
      <label className="vg-check">
        <input type="checkbox" checked={hidden} onChange={(event) => setHidden(event.target.checked)} />
        {t`Cacher aux joueurs ce qu'il fallait`}
      </label>
      <div className="vg-group" role="group" aria-label={t`À qui`}>
        {sheets.map(({ id, name }) => (
          <button
            key={id}
            type="button"
            className="vg-button"
            aria-pressed={present.includes(id)}
            onClick={() => setChosen(present.includes(id) ? present.filter((one) => one !== id) : [...present, id])}
          >
            {name}
          </button>
        ))}
      </div>
      <button
        type="button"
        className="vg-button is-primary main-action"
        disabled={present.length === 0}
        onClick={() => {
          void send('AskRoll', present, rollId, difficulty[dice.method], hidden);
          setChosen([]);
        }}
      >
        {t`Demander`}
      </button>
      {waiting.map(({ id, name, ask }) => (
        <div key={id} className="gauge-line">
          <span className="vg-quiet">{t`En attente : ${name}, ${ask!.name}`}</span>
          <button type="button" className="vg-button" aria-label={t`Annuler le jet de ${name}`} onClick={() => void send('CancelAsk', id)}>
            {t`Annuler`}
          </button>
        </div>
      ))}
    </>
  );
}

function SecretRoll({ system, send }: { system: SystemPack; send: Send }) {
  const ids = Object.keys(system.dice);
  const [diceId, setDiceId] = useState(ids[0] ?? '');
  const [scores, setScores] = useState<Record<DiceMethod['method'], number>>({ sum: 5, under: 50, pool: 8 });
  const dice = system.dice[diceId];
  if (!dice) return null;
  const label = { sum: t`Bonus`, under: t`Score`, pool: t`Dés à lancer` }[dice.method];

  return (
    <>
      <h3>{t`Jet du MJ`}</h3>
      {ids.length > 1 && (
        <select className="vg-input" aria-label={t`Dés`} value={diceId} onChange={(event) => setDiceId(event.target.value)}>
          {ids.map((id) => (
            <option key={id} value={id}>
              {say(system.dice[id].name)}
            </option>
          ))}
        </select>
      )}
      <div className="gauge-line">
        <span>{label}</span>
        <NumberSteps
          label={label}
          value={scores[dice.method]}
          min={dice.method === 'sum' ? -99 : 0}
          max={200}
          onChange={(value) => setScores({ ...scores, [dice.method]: value })}
        />
      </div>
      <button type="button" className="vg-button main-action" onClick={() => void send('RollInSecret', diceId, scores[dice.method])}>
        {t`Jet secret`}
      </button>
    </>
  );
}
