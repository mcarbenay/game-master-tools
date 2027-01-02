import { useState } from 'react';
import { simplify } from '../ambiance/search';
import { Slider } from '../ambiance/Slider';
import type { AppState } from '../ambiance/types';
import type { Ask, Send } from '../ambiance/useRemote';
import { Damage } from '../characters/Damage';
import { GaugeTile, gaugeText } from '../characters/GaugeTile';
import { SheetEditor } from '../characters/SheetEditor';
import { StatesCarried, StatesEditor } from '../characters/States';
import { TeamGauges } from '../characters/TeamGauges';
import type { CharacterSheet, CharactersState, GaugeState, SystemPack } from '../characters/types';
import { gaugesOf, say } from '../characters/useSystem';
import type { Person, RoomState, TokenState } from '../people/types';
import { AddCharacter } from '../teams/AddCharacter';
import { Cast, CastName } from '../teams/Cast';
import { CharacterOwners } from '../teams/CharacterOwners';
import { MasterMedias } from '../teams/MasterMedias';
import { PlayerRound } from '../teams/PlayerRound';
import { MuteButton } from '../teams/PlayersSounds';
import { Portrait } from '../teams/Portrait';
import type { PlayerRef, TeamCharacter, TeamSummary } from '../teams/types';
import { t } from '../i18n';

const SUGGESTIONS = 3;
const MAX_FOUND = 8;
/** What fits beside a name. The others are read once the character is open. */
const SUMMED_UP = 2;

interface Props {
  characters: CharactersState;
  /** All those that can be given to a character. */
  states: TokenState[];
  team: TeamSummary | undefined;
  system: SystemPack | null;
  people: Person[];
  send: Send;
  ask: Ask;
  state: AppState;
  room: RoomState;
}

/** The characters of this evening, and the way in for the others of the team. */
export function CharactersZone({ characters, states, team, system, people, send, ask, state, room }: Props) {
  const [openId, setOpenId] = useState<string | null>(null);
  const { sheets, voices, teamMedias } = characters;
  const playersOf = ({ id, players }: CharacterSheet) => {
    const tonight = team?.players.filter((player) => player.characterId === id) ?? [];
    return tonight.length > 0 ? tonight : players;
  };
  const medias = { send, voice: state.voice, live: true, shown: room.pictures };

  return (
    <section className="zone-body in-play" aria-labelledby="zone-title">
      <div className="in-play-head">
        <h2 id="zone-title">{t`En jeu ce soir`}</h2>
        {team && (
          <div className="in-play-sounds">
            <label>
              {t`Sons des joueurs`}
              <Slider
                label={t`Volume des sons des joueurs`}
                value={state.volumes.voices}
                onChange={(value) => void send('SetVolume', 'voices', value)}
              />
            </label>
            <button
              type="button"
              className="vg-button mute"
              aria-pressed={voices.muted}
              onClick={() => void send('MuteSounds', null, !voices.muted)}
            >
              {voices.muted ? t`Sons coupés pour tous` : t`Couper pour tous`}
            </button>
          </div>
        )}
      </div>
      {!characters.system && <NoSystem />}
      {system && team && (
        <TeamGauges system={system} values={characters.teamGauges} onChange={(id, change) => void send('ChangeTeamGauge', id, change)} />
      )}
      {system && team?.characters.length === 0 && (
        <p>{t`L'équipe n'a pas encore de personnage. Chaque joueur crée le sien sur son téléphone, ou tu l'ajoutes ici.`}</p>
      )}
      {system && sheets.length === 0 && team && team.characters.length > 0 && (
        <p>{t`Personne n'est encore en jeu. Chaque joueur choisit son personnage sur son téléphone, ou tu le fais entrer ici.`}</p>
      )}
      {system &&
        sheets.map((sheet) => (
          <InPlay
            key={sheet.id}
            sheet={sheet}
            system={system}
            states={states}
            people={people}
            players={playersOf(sheet)}
            mutedPlayers={voices.mutedPlayers}
            open={sheet.id === openId}
            onOpen={(open) => setOpenId(open ? sheet.id : null)}
            send={send}
          >
            {team && sheet.medias.length > 0 && (
              <section>
                <h3 className="label">{t`Images et sons`}</h3>
                <MasterMedias {...medias} teamId={team.id} characterId={sheet.id} owner={sheet.name} medias={sheet.medias} />
              </section>
            )}
          </InPlay>
        ))}
      {system && team && <Entrance team={team} inPlay={sheets} people={people} send={send} ask={ask} onEntered={setOpenId} />}
      {team && teamMedias.length > 0 && (
        <section className="team-medias">
          <h3>{t`Images et sons de l'équipe`}</h3>
          <MasterMedias {...medias} teamId={team.id} characterId={null} owner={t`l'équipe`} medias={teamMedias} />
        </section>
      )}
    </section>
  );
}

interface InPlayProps {
  sheet: CharacterSheet;
  system: SystemPack;
  states: TokenState[];
  people: Person[];
  /** Who plays it tonight, or else whose it is. */
  players: PlayerRef[];
  mutedPlayers: string[];
  open: boolean;
  onOpen: (open: boolean) => void;
  send: Send;
  children: React.ReactNode;
}

/** One line for a character, and everything about it once open. */
function InPlay({ sheet, system, states, people, players, mutedPlayers, open, onOpen, send, children }: InPlayProps) {
  const [editing, setEditing] = useState(false);
  const { id, name, role } = sheet;
  const playerIds = players.map((player) => player.id);
  const muted = playerIds.length > 0 && playerIds.every((one) => mutedPlayers.includes(one));
  const names = players.map((player) => player.name).join(', ');
  const setGauge = (gauge: string, next: GaugeState) => void send('SetGauge', id, gauge, next);

  return (
    <article className="character" aria-label={name}>
      <div className="character-line">
        <Portrait name={name} medias={sheet.medias} />
        <CastName name={name} role={role} />
        <span className="character-players">
          {players.slice(0, 2).map((player) => (
            <PlayerRound key={player.id} player={player} people={people} />
          ))}
          <span>{names || <span className="vg-quiet">{t`Sans joueur`}</span>}</span>
        </span>
        <span className="character-gauges-now">
          {system.gauges.slice(0, SUMMED_UP).map((gauge) => (
            <span key={gauge.id}>
              <span className="vg-quiet">{say(gauge.name)}</span>
              {gaugeText(gauge, sheet.gauges[gauge.id])}
            </span>
          ))}
        </span>
        <button
          type="button"
          className="vg-button"
          aria-expanded={open}
          aria-label={open ? t`Replier ${name}` : t`Ouvrir ${name}`}
          onClick={() => onOpen(!open)}
        >
          {open ? t`Replier` : t`Ouvrir`}
        </button>
      </div>
      {!open && sheet.states.length > 0 && <StatesCarried states={sheet.states} />}
      {open && (
        <div className="character-body">
          <div className="gauges">
            {gaugesOf(system, sheet).map((gauge) => (
              <GaugeTile key={gauge.id} gauge={gauge} state={sheet.gauges[gauge.id]} onChange={(next) => setGauge(gauge.id, next)} />
            ))}
          </div>
          <Damage system={system} sheet={sheet} onTake={(damage, value) => void send('TakeDamage', id, damage, value)} />
          <StatesEditor characterId={id} carried={sheet.states} states={states} send={send} />
          <div className="actions">
            <button type="button" className="vg-button" aria-expanded={editing} onClick={() => setEditing(!editing)}>
              {editing ? t`Fermer la fiche` : t`Voir la fiche`}
            </button>
            {playerIds.length > 0 && (
              <MuteButton
                muted={muted}
                label={t`Couper les sons de ${names}`}
                onMute={(next) => void send('MuteSounds', playerIds, next)}
              />
            )}
            <button type="button" className="vg-link" onClick={() => void send('SetInPlay', id, false)}>
              {t`Sortir du jeu`}
            </button>
          </div>
          {editing && (
            <>
              <SheetEditor
                system={system}
                sheet={sheet}
                actions={{
                  rename: (next) => void send('RenameCharacter', id, next),
                  setTrait: (trait, value) => void send('SetTrait', id, trait, value),
                  setGauge,
                  setKind: (kind) => void send('SetKind', id, kind),
                  setEntry: (list, entry) => send('SetEntry', id, list, entry),
                  removeEntry: (list, entry) => void send('RemoveEntry', id, list, entry),
                }}
              />
              <CharacterOwners id={id} name={name} players={sheet.players} people={people} send={send} />
            </>
          )}
          {children}
        </div>
      )}
    </article>
  );
}

interface EntranceProps {
  team: TeamSummary;
  inPlay: CharacterSheet[];
  people: Person[];
  send: Send;
  ask: Ask;
  onEntered: (id: string) => void;
}

/** Everyone else of the team: found by name, or in the whole company. */
function Entrance({ team, inPlay, people, send, ask, onEntered }: EntranceProps) {
  const [search, setSearch] = useState('');
  const [whole, setWhole] = useState(false);
  const [adding, setAdding] = useState(false);
  const isIn = (one: TeamCharacter) => inPlay.some((sheet) => sheet.id === one.id);
  const others = team.characters.filter((one) => !isIn(one));
  const wanted = simplify(search.trim());
  // Those anyone may play are the likeliest to join.
  const shown = wanted
    ? others.filter((one) => simplify(`${one.name} ${one.role}`).includes(wanted)).slice(0, MAX_FOUND)
    : [...others].sort((a, b) => Number(b.everyone) - Number(a.everyone)).slice(0, SUGGESTIONS);

  const enter = async (id: string) => {
    if (!(await send('SetInPlay', id, true))) return;
    setSearch('');
    onEntered(id);
  };

  return (
    <section className="entrance" aria-labelledby="entrance">
      <h3 id="entrance" className="label">
        {t`Faire entrer un personnage`}
      </h3>
      <div className="entrance-row">
        {others.length > SUGGESTIONS && (
          <input
            type="search"
            className="vg-input"
            aria-labelledby="entrance"
            placeholder={t`Chercher parmi les ${others.length} autres`}
            value={search}
            onChange={(event) => setSearch(event.target.value)}
          />
        )}
        {shown.map((one) => (
          <button key={one.id} type="button" className="vg-button" onClick={() => void enter(one.id)}>
            {one.name}
          </button>
        ))}
        {wanted && shown.length === 0 && <span className="vg-quiet">{t`Aucun personnage ne correspond.`}</span>}
        {others.length > SUGGESTIONS && (
          <button type="button" className="vg-link" aria-expanded={whole} onClick={() => setWhole(!whole)}>
            {whole ? t`Masquer la troupe` : t`Toute la troupe`}
          </button>
        )}
        <button type="button" className="vg-link" aria-expanded={adding} onClick={() => setAdding(!adding)}>
          {t`Nouveau personnage`}
        </button>
      </div>
      <AddCharacter
        open={adding}
        team={team}
        people={people}
        ask={ask}
        onClose={() => setAdding(false)}
        onAdded={(id) => void enter(id)}
      />
      {whole && (
        <Cast
          team={team}
          characters={team.characters}
          people={people}
          badge={(one) => (isIn(one) ? <span className="vg-ready">{t`en jeu`}</span> : undefined)}
          onTouch={(one) => (isIn(one) ? onEntered(one.id) : void enter(one.id))}
        />
      )}
    </section>
  );
}

export const NoSystem = () => (
  <p className="vg-quiet">
    {t`Cette partie n'a pas de système de jeu. Il se choisit dans l'atelier, à la page « Présentation » de la campagne, puis s'installe avec elle.`}
  </p>
);
