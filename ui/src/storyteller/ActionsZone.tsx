import { useState } from 'react';
import type { Ask, Send } from '../ambiance/useRemote';
import { Choices, nothingChosen, usePrepared } from '../characters/Choices';
import { NumberSteps } from '../characters/NumberSteps';
import type { CharactersState, Chosen, Prepared, SystemPack } from '../characters/types';
import { say } from '../characters/useSystem';
import { t } from '../i18n';
import { JournalView } from '../teams/JournalView';
import { NoteForm } from '../teams/NoteForm';
import { teamJournal } from '../teams/api';
import type { Counter } from '../table/types';
import { TableCounters } from './TableCounters';
import { NoSystem } from './CharactersZone';

interface Props {
  characters: CharactersState;
  system: SystemPack | null;
  send: Send;
}

interface ZoneProps extends Props {
  ask: Ask;
  counters: Counter[] | null;
  /** The game master, who wrote some of the notes. */
  me: string | undefined;
  /** The note is what they came for. */
  noting: boolean;
}

/** What the game master asks for and throws, and everything that was rolled. */
export function ActionsZone({ characters, system, send, ask, me, noting, counters }: ZoneProps) {
  const { teamId, journalVersion } = characters;
  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <h2 id="zone-title">{t`Actions`}</h2>
      {!characters.system && <NoSystem />}
      <div className="zone-columns">
        {system && (
          <div className="stack">
            <AskRoll characters={characters} system={system} send={send} />
            <SecretRoll system={system} send={send} ask={ask} />
          </div>
        )}
        <div className="stack">
          <TableCounters counters={counters} send={send} />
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
  /** By the way of throwing dice. */
  const [difficulties, setDifficulties] = useState<Record<string, number>>({});
  const [hidden, setHidden] = useState(false);
  const [chosen, setChosen] = useState<string[]>([]);
  const present = chosen.filter((id) => sheets.some((sheet) => sheet.id === id));
  const waiting = sheets.filter((sheet) => sheet.ask);

  if (!roll || !dice) return null;
  const { levels } = dice.difficulty ?? {};
  const difficulty = difficulties[roll.dice] ?? dice.difficulty?.start ?? 0;
  const label = dice.difficulty ? say(dice.difficulty.name) : '';
  const change = (value: number) => setDifficulties({ ...difficulties, [roll.dice]: value });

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
      {dice.difficulty && (
        <div className="gauge-line">
          <span>{label}</span>
          {levels ? (
            <select className="vg-input" aria-label={label} value={difficulty} onChange={(event) => change(Number(event.target.value))}>
              {levels.map((level) => (
                <option key={level.value} value={level.value}>
                  {say(level.name)}
                </option>
              ))}
            </select>
          ) : (
            <NumberSteps label={label} value={difficulty} min={0} max={999} onChange={change} />
          )}
        </div>
      )}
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
          void send('AskRoll', present, rollId, difficulty, hidden);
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

function SecretRoll({ system, send, ask }: { system: SystemPack; send: Send; ask: Ask }) {
  const ids = Object.keys(system.dice);
  const [diceId, setDiceId] = useState(ids[0] ?? '');
  /** Both by the way of throwing dice. */
  const [scores, setScores] = useState<Record<string, number>>({});
  const [choices, setChoices] = useState<Record<string, Chosen>>({});
  const dice = system.dice[diceId];
  const score = scores[diceId] ?? dice?.score?.usual ?? 0;
  const chosen = choices[diceId] ?? nothingChosen;
  const prepared = usePrepared(
    async () => (dice?.choices ? ask<Prepared>('PrepareInSecret', diceId, score, chosen) : null),
    [ask, system, diceId, score, chosen],
  );
  if (!dice) return null;
  const label = dice.score ? say(dice.score.name) : t`Score`;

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
          value={score}
          min={dice.score?.signed ? -99 : 0}
          max={200}
          onChange={(value) => setScores({ ...scores, [diceId]: value })}
        />
      </div>
      <Choices dice={dice} prepared={prepared} chosen={chosen} onChange={(next) => setChoices({ ...choices, [diceId]: next })} />
      <button type="button" className="vg-button main-action" onClick={() => void send('RollInSecret', diceId, score, chosen)}>
        {t`Jet secret`}
      </button>
    </>
  );
}
