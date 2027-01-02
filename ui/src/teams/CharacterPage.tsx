import { useEffect, useState } from 'react';
import type { Remote } from '../ambiance/useRemote';
import { Damage } from '../characters/Damage';
import { GaugeTile } from '../characters/GaugeTile';
import { StatesEditor } from '../characters/States';
import { SheetEditor } from '../characters/SheetEditor';
import type { CharacterSheet, GaugeState } from '../characters/types';
import type { TokenState } from '../people/types';
import { gaugesOf, useSystem } from '../characters/useSystem';
import { call } from '../table/api';
import { t } from '../i18n';
import { GroupField } from './AddCharacter';
import { MasterMedias } from './MasterMedias';
import { PlayerRound } from './PlayerRound';
import { Portrait } from './Portrait';
import { TextField } from './TextField';
import type { TeamCharacter, TeamSummary } from './types';

interface Props {
  team: TeamSummary;
  character: TeamCharacter;
  remote: Remote;
  onClose: () => void;
}

/** Everything about one character, before or during a game. */
export function CharacterPage({ team, character, remote, onClose }: Props) {
  const { id, name, role, group, everyone, players, medias } = character;
  const { send, people, state } = remote;
  const [opened, setOpened] = useState(false);
  const [sure, setSure] = useState(false);
  const owned = players.map((player) => player.id);
  const others = people.filter((person) => !person.gameMaster && !team.players.some((player) => player.id === person.id));

  const give = (playerId: string, given: boolean) =>
    void send('SetPlayers', id, given ? [...owned, playerId] : owned.filter((one) => one !== playerId));

  return (
    <>
      <button type="button" className="back" onClick={onClose}>
        {t`Tous les personnages`}
      </button>
      <div className="character-head">
        <Portrait name={name} medias={medias} large />
        <div className="character-fields">
          <TextField label={t`Nom`} value={name} required onSave={(next) => void send('RenameCharacter', id, next)} />
          <TextField label={t`Rôle, en quelques mots`} value={role} onSave={(next) => void send('SetRole', id, next)} />
          {team.groups.length > 0 && (
            <GroupField team={team} value={group ?? ''} onChange={(next) => void send('SetGroup', id, next || null)} />
          )}
        </div>
        <fieldset>
          <legend>{t`Joué par`}</legend>
          {[...team.players, ...others].map((player) => (
            <label key={player.id} className="vg-check">
              <input type="checkbox" checked={owned.includes(player.id)} onChange={(event) => give(player.id, event.target.checked)} />
              <PlayerRound player={player} people={people} />
              {player.name}
            </label>
          ))}
          <label className="vg-check">
            <input type="checkbox" checked={everyone} onChange={(event) => void send('SetEveryone', id, event.target.checked)} />
            {t`Tous, à tour de rôle`}
          </label>
        </fieldset>
      </div>
      <div className="two-columns">
        <section>
          <h2>{t`Images et sons`}</h2>
          <MasterMedias teamId={team.id} characterId={id} owner={name} medias={medias} send={send} voice={state?.voice ?? null} />
        </section>
        <section>
          <h2>{t`Fiche`}</h2>
          {!team.hasSystem && (
            <p className="vg-quiet">{t`La fiche demande une campagne de ce jeu sur la table, avec son système de jeu.`}</p>
          )}
          {team.hasSystem && !opened && (
            <p className="vg-quiet">{t`Les caractéristiques et les compétences se remplissent ici, ou sur le téléphone de qui joue.`}</p>
          )}
          {opened && <Sheet character={character} remote={remote} />}
          <div className="actions">
            {team.hasSystem && (
              <button type="button" className="vg-button" aria-expanded={opened} onClick={() => setOpened(!opened)}>
                {opened ? t`Fermer la fiche` : t`Ouvrir la fiche`}
              </button>
            )}
            <button
              type="button"
              className="vg-button is-danger"
              onClick={async () => {
                if (!sure) setSure(true);
                else if (await send('RemoveCharacter', id)) onClose();
              }}
            >
              {sure ? t`Oui, retirer ${name} et sa fiche` : t`Retirer de l'équipe`}
            </button>
          </div>
        </section>
      </div>
    </>
  );
}

/** states: all those that can be given. */
interface Opened {
  system: string;
  sheet: CharacterSheet;
  states: TokenState[];
}

function Sheet({ character: { id, name }, remote }: { character: TeamCharacter; remote: Remote }) {
  const { send, characters } = remote;
  const [read, setRead] = useState<Opened | null>(null);
  const [problem, setProblem] = useState('');
  const [changes, setChanges] = useState(0);
  // During a game, the players change it too.
  const live = characters.sheets.find((sheet) => sheet.id === id);

  useEffect(() => {
    let left = false;
    call<Opened>(`/characters/${id}`).then(
      (answer) => !left && setRead(answer),
      (error: Error) => !left && setProblem(error.message),
    );
    return () => {
      left = true;
    };
  }, [id, name, changes, live]);

  const system = useSystem(read?.system ?? null);
  if (problem) return <p className="vg-alert">{problem}</p>;
  if (!read || !system) return <p className="vg-quiet">{t`La fiche arrive…`}</p>;

  const change = async (command: string, ...values: unknown[]) => {
    const changed = await send(command, id, ...values);
    setChanges((count) => count + 1);
    return changed;
  };
  return (
    <>
      <div className="gauges">
        {gaugesOf(system, read.sheet).map((gauge) => (
          <GaugeTile
            key={gauge.id}
            gauge={gauge}
            state={read.sheet.gauges[gauge.id]}
            onChange={(state: GaugeState) => void change('SetGauge', gauge.id, state)}
          />
        ))}
      </div>
      <Damage system={system} sheet={read.sheet} onTake={(damage, value) => void change('TakeDamage', damage, value)} />
      <StatesEditor
        characterId={id}
        carried={read.sheet.states}
        states={read.states}
        send={async (command, ...values) => {
          const changed = await send(command, ...values);
          setChanges((count) => count + 1);
          return changed;
        }}
      />
      <SheetEditor
        system={system}
        sheet={read.sheet}
        actions={{
          rename: (next) => void change('RenameCharacter', next),
          setTrait: (trait, value) => void change('SetTrait', trait, value),
          setGauge: (gauge, state) => void change('SetGauge', gauge, state),
          setKind: (kind) => void change('SetKind', kind),
          setEntry: (list, entry) => change('SetEntry', list, entry),
          removeEntry: (list, entry) => void change('RemoveEntry', list, entry),
        }}
      />
    </>
  );
}
