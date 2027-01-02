import { useState } from 'react';
import { Icon } from '../ambiance/Icon';
import { Damage } from '../characters/Damage';
import { GaugeTile } from '../characters/GaugeTile';
import { RollPanel } from '../characters/RollPanel';
import { RollResult } from '../characters/RollResult';
import { StatesCarried } from '../characters/States';
import { SheetEditor, type SheetActions } from '../characters/SheetEditor';
import { TeamGauges } from '../characters/TeamGauges';
import type { Prepared, RollAnswer, SheetState } from '../characters/types';
import { choicesOf, difficultyText, gaugesOf, say, signed, useSystem } from '../characters/useSystem';
import { JournalView } from '../teams/JournalView';
import { NoteForm } from '../teams/NoteForm';
import { addOwnMedia } from '../teams/api';
import { FirstMedias, useFirstMedias } from '../teams/FirstMedias';
import { portraitOf } from '../teams/Medias';
import { OVER_STAYS, TimerDial } from '../table/TimerDial';
import { leave } from './api';
import { MyCharacters } from './MyCharacters';
import { PlayerSounds } from './PlayerSounds';
import type { Person, RoomState } from './types';
import type { AskRoom } from './useRoom';
import { t } from '../i18n';

interface Props {
  me: Person;
  room: RoomState;
  sheet: SheetState;
  ask: AskRoom;
  problem: string;
  onLeft: () => void;
}

const MAX_ROLLS = 5;

/** The phone of a player: the state of the character, the rolls, and what happens at the table. */
export function PlayerScreen({ me, room, sheet: { system: address, sheet, characters, team, journal, teamMedias, voices, mine, teamGauges }, ask, problem, onLeft }: Props) {
  const [tab, setTab] = useState<'rolls' | 'sheet' | 'sounds' | 'journal' | 'table'>('rolls');
  const [preparing, setPreparing] = useState(false);
  const firstMedias = useFirstMedias();
  const [rollId, setRollId] = useState<string | null>(null);
  const system = useSystem(address);
  const { playing, scene, screen, present, rolls } = room;
  const ready = playing !== null && system && sheet;
  const others = characters.filter((one) => one.id !== sheet?.id);
  const waiting = others.find((one) => one.ask);
  const done = async (answer: Promise<unknown>) => (await answer) !== null;
  const portrait = sheet && portraitOf(sheet.medias);
  const roll = ready ? system.rolls.find((one) => one.id === rollId) : undefined;

  const create = async (name: string, files: File[]) => {
    const id = await ask<string>('CreateCharacter', name);
    if (id) await firstMedias.sendAll(files, (file) => addOwnMedia(id, file));
  };
  const pictures = teamMedias.filter((media) => media.kind === 'image');

  const actions: SheetActions = {
    rename: (name) => void ask('RenameCharacter', name),
    setTrait: (id, value) => void ask('SetTrait', id, value),
    setGauge: (id, state) => void ask('SetGauge', id, state),
    setKind: (id) => void ask('SetKind', id),
    setEntry: (list, entry) => done(ask('SetEntry', list, entry)),
    removeEntry: (list, id) => void ask('RemoveEntry', list, id),
  };

  const notes = playing !== null && team && (
    <>
      <NoteForm onSave={(text) => done(ask('WriteNote', text))} />
      <JournalView
        address="/room/journal"
        version={journal}
        me={me.id}
        onChangeNote={(id, text) => done(ask('ChangeNote', id, text))}
        onRemoveNote={(id) => done(ask('RemoveNote', id))}
      />
    </>
  );

  const table = (
    <>
      {playing === null && <p>{t`La partie va bientôt commencer.`}</p>}
      {playing !== null && screen !== 'black' && scene && <h2>{scene.title}</h2>}
      {playing && !address && <p className="vg-quiet">{t`Cette campagne n'a pas de système de jeu, donc pas de fiches ni de jets.`}</p>}
      {rolls.length > 0 && <h3>{t`Derniers jets`}</h3>}
      {rolls.slice(0, MAX_ROLLS).map((one) => (
        <RollResult key={one.id} {...one} />
      ))}
      {pictures.length > 0 && (
        <>
          <h3>{team}</h3>
          <div className="pictures">
            {pictures.map((picture) => (
              <a key={picture.id} href={picture.address} target="_blank" rel="noreferrer">
                <img src={picture.address} alt={picture.name} loading="lazy" />
              </a>
            ))}
          </div>
        </>
      )}
      <p>{t`À table : ${present.join(', ')}`}</p>
      <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
        {t`Ce n'est pas moi`}
      </button>
    </>
  );

  return (
    <div className="player vg">
      <header className="vg-hero">
        {portrait && <img className="portrait" src={portrait} alt="" />}
        <div>
          <h1 className="vg-name">{sheet?.name || me.name}</h1>
          <p className="vg-quiet">{sheet?.name ? me.name : playing || t`Joueur`}</p>
        </div>
        {ready && sheet.penalty !== 0 && (
          <div className="malus">
            <span className="vg-quiet">{t`Malus`}</span>
            <strong>{signed(sheet.penalty)}</strong>
          </div>
        )}
        {mine.length > 0 && !preparing && (
          <button type="button" className="vg-button is-icon" aria-label={t`Préparer mes personnages`} onClick={() => setPreparing(true)}>
            <Icon name="settings" />
          </button>
        )}
      </header>
      <main>
        {(room.timer || room.counters.length > 0) && (
          <div className="shared-tools">
            {room.timer && <TimerDial timer={room.timer} hideAfter={OVER_STAYS} />}
            {room.counters.map(({ id, name, value }) => (
              <div key={id} className="vg-counter">
                <span>{name}</span>
                <strong>{value}</strong>
              </div>
            ))}
          </div>
        )}
        {problem && <p className="notice">{problem}</p>}
        {firstMedias.problem && (
          <p className="notice" role="alert">
            {firstMedias.problem}
          </p>
        )}
        {preparing && <MyCharacters characters={mine} ask={ask} onClose={() => setPreparing(false)} />}
        {!preparing && !ready && (
          <>
            {playing !== null && system && team && !sheet && characters.length > 0 && (
              <section className="stack-tight" aria-labelledby="free">
                <h3 id="free">{t`Jouer un personnage de la troupe`}</h3>
                <div className="vg-group">
                  {characters.map((one) => (
                    <button key={one.id} type="button" className="vg-button" onClick={() => void ask('PlayCharacter', one.id)}>
                      {one.name}
                    </button>
                  ))}
                </div>
              </section>
            )}
            {playing !== null && system && team && (
              <NewCharacter
                title={t`Tu n'as pas encore de personnage dans « ${team} ».`}
                onCreate={(name, files) => void create(name, files)}
              />
            )}
            {table}
            {notes && <h3>{t`Journal`}</h3>}
            {notes}
          </>
        )}
        {!preparing && ready && roll && (
          <RollPanel
            key={roll.id}
            system={system}
            sheet={sheet}
            teamGauges={teamGauges}
            roll={roll}
            prepare={(request) => ask<Prepared>('PrepareRoll', request)}
            throwDice={(request) => ask<RollAnswer>('Roll', request)}
            onClose={() => setRollId(null)}
          />
        )}
        {!preparing && ready && !roll && (
          <>
            {sheet.ask && (
              <div className="vg-ask">
                <span>
                  {t`Le MJ demande`}
                  <br />
                  <strong>{sheet.ask.name}</strong>
                  {sheet.ask.difficulty != null && (
                    <>
                      <br />
                      {difficultyText(system.dice[system.rolls.find((one) => one.id === sheet.ask!.rollId)!.dice], sheet.ask.difficulty)}
                    </>
                  )}
                </span>
                <button type="button" className="vg-button" onClick={() => setRollId(sheet.ask!.rollId)}>
                  {t`Lancer`}
                </button>
              </div>
            )}
            {others.length > 0 && (
              <label className="vg-field">
                {t`Personnage joué`}
                <select className="vg-input" value={sheet.id} onChange={(event) => void ask('PlayCharacter', event.target.value)}>
                  {characters.map((one) => (
                    <option key={one.id} value={one.id}>
                      {one.name}
                    </option>
                  ))}
                </select>
              </label>
            )}
            {waiting && (
              <div className="vg-ask">
                <span>
                  {t`Le MJ demande un jet à ${waiting.name}`}
                  <br />
                  <strong>{waiting.ask!.name}</strong>
                </span>
                <button type="button" className="vg-button" onClick={() => void ask('PlayCharacter', waiting.id)}>
                  {t`Le jouer`}
                </button>
              </div>
            )}
            {sheet.states.length > 0 && <StatesCarried states={sheet.states} />}
            <div className="gauges">
              {gaugesOf(system, sheet).map((gauge) => (
                <GaugeTile
                  key={gauge.id}
                  gauge={gauge}
                  state={sheet.gauges[gauge.id]}
                  onChange={(state) => actions.setGauge(gauge.id, state)}
                />
              ))}
            </div>
            <TeamGauges system={system} values={teamGauges} onChange={(id, change) => void ask('ChangeTeamGauge', id, change)} />
            <Damage system={system} sheet={sheet} onTake={(id, value) => void ask('TakeDamage', id, value)} />
            <div className="vg-segments" role="group" aria-label={t`Rubriques de la fiche`}>
              <button type="button" className="vg-button" aria-pressed={tab === 'rolls'} onClick={() => setTab('rolls')}>
                {t`Jets`}
              </button>
              <button type="button" className="vg-button" aria-pressed={tab === 'sheet'} onClick={() => setTab('sheet')}>
                {t`Fiche`}
              </button>
              <button type="button" className="vg-button" aria-pressed={tab === 'sounds'} onClick={() => setTab('sounds')}>
                {t`Sons`}
              </button>
              <button type="button" className="vg-button" aria-pressed={tab === 'journal'} onClick={() => setTab('journal')}>
                {t`Journal`}
              </button>
              <button type="button" className="vg-button" aria-pressed={tab === 'table'} onClick={() => setTab('table')}>
                {t`Table`}
              </button>
            </div>
            {tab === 'rolls' &&
              system.rolls.map((one) => (
                <button key={one.id} type="button" className="vg-roll" onClick={() => setRollId(one.id)}>
                  <span>
                    {say(one.name)}
                    <br />
                    <span className="vg-quiet">{partsOf(system, one.add)}</span>
                  </span>
                </button>
              ))}
            {tab === 'sheet' && (
              <>
                <SheetEditor key={sheet.id} system={system} sheet={sheet} actions={actions} />
                <details>
                  <summary>{t`Jouer aussi quelqu'un d'autre`}</summary>
                  <NewCharacter onCreate={(name, files) => void create(name, files)} />
                </details>
              </>
            )}
            {tab === 'sounds' && (
              <PlayerSounds key={sheet.id} sheet={sheet} teamMedias={teamMedias} voices={voices} ask={ask} onPrepare={() => setPreparing(true)} />
            )}
            {tab === 'journal' && notes}
            {tab === 'table' && table}
          </>
        )}
      </main>
    </div>
  );
}

function NewCharacter({ title, onCreate }: { title?: string; onCreate: (name: string, files: File[]) => void }) {
  const [name, setName] = useState('');
  const [files, setFiles] = useState<File[]>([]);
  return (
    <form
      className="card"
      onSubmit={(event) => {
        event.preventDefault();
        onCreate(name, files);
        setName('');
        setFiles([]);
      }}
    >
      {title && <p>{title}</p>}
      <label className="vg-field">
        {t`Nom du personnage`}
        <input className="vg-input" required maxLength={60} value={name} onChange={(event) => setName(event.target.value)} />
      </label>
      <FirstMedias files={files} onChange={setFiles} />
      <button type="submit" className="vg-button is-primary">
        {t`Créer mon personnage`}
      </button>
    </form>
  );
}

const partsOf = (system: Parameters<typeof choicesOf>[0], add: (string | string[])[]) =>
  add
    .map((part) => choicesOf(system, part))
    .map((choice) => choice.only?.name ?? choice.groups.map((group) => say(group.name)).join(' / '))
    .join(' + ');
