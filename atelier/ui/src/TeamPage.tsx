import { useEffect, useState } from 'react';
import { Link, useLocation } from 'wouter';
import { TeamJournal } from './TeamJournal';
import { entryText, gaugeText, kindOf, portraitOf, readPack, say, teams, type Character, type Pack, type Team, type TeamMedia } from './teams';
import { reasonOf } from './uploads';
import { useStore } from './documentStore';
import { campaigns } from './stores';
import { TopBar } from './TopBar';
import { useSystems } from './useSystems';
import { useTeam } from './useTeams';
import { locale, t } from './i18n';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });
const moment = new Intl.DateTimeFormat(locale, { dateStyle: 'long', timeStyle: 'short' });

/** A team, as it was at the end of its last game. It is read here, and changed on the table. */
export function TeamPage({ id }: { id: string }) {
  const { loading, value: team } = useTeam(id);
  return (
    <>
      <TopBar place="teams" />
      <main className="home">
        <Link href="/teams" className="back">{t`Toutes les équipes`}</Link>
        {loading === 'waiting' && <p>{t`Chargement…`}</p>}
        {loading === 'failed' && !team && <p role="alert">{t`Cette équipe n’est pas dans l’atelier, ou le serveur ne répond pas.`}</p>}
        {team && <TeamView team={team} />}
      </main>
    </>
  );
}

function TeamView({ team }: { team: Team }) {
  const { nameOf } = useSystems();
  const known = useStore(campaigns).entries.map((entry) => entry.document.id);
  const [pack, setPack] = useState<Pack | null>(null);
  useEffect(() => {
    readPack(team.game).then(setPack, () => {});
  }, [team.game]);

  return (
    <>
      <h1>{team.name}</h1>
      <p className="quiet">{t`${nameOf(team.game)}, à jour du ${moment.format(new Date(team.updatedAt))}. L’équipe se modifie sur la table.`}</p>

      <section className="panel">
        <h2>{t`Personnages`}</h2>
        {team.characters.length === 0 && <p className="quiet">{t`Aucun personnage.`}</p>}
        {(pack?.teamGauges ?? []).map((gauge) => (
          <p key={gauge.id}>{t`${say(gauge.name)} : ${team.gauges?.[gauge.id] ?? 0}`}</p>
        ))}
        {team.characters.map((character) => (
          <CharacterSheet key={character.id} teamId={team.id} character={character} pack={pack} />
        ))}
      </section>

      {team.medias && team.medias.length > 0 && (
        <section className="panel">
          <h2>{t`Images et sons de l’équipe`}</h2>
          <Medias teamId={team.id} medias={team.medias} />
        </section>
      )}

      <section className="panel">
        <h2>{t`Campagnes jouées`}</h2>
        <ul className="systems">
          {Object.entries(team.campaigns).map(([id, run]) => (
            <li key={id}>
              <span>
                <strong>{run.name}</strong>{' '}
                {run.lastPlayed && <span className="quiet">{t`dernière partie le ${day.format(new Date(run.lastPlayed))}`}</span>}
              </span>
              {known.includes(id) && (
                <Link href={`/campaigns/${id}/games`} aria-label={t`Voir la progression dans ${run.name}`}>
                  {t`Voir la progression`}
                </Link>
              )}
            </li>
          ))}
        </ul>
      </section>

      <section className="panel">
        <h2>{t`Journal`}</h2>
        <TeamJournal journal={team.journal} />
      </section>

      <Copy team={team} />
    </>
  );
}

function CharacterSheet({ teamId, character, pack }: { teamId: string; character: Character; pack: Pack | null }) {
  const portrait = portraitOf(character);
  const kind = pack && kindOf(pack, character);
  const players = character.players.map((player) => player.name).join(', ');
  return (
    <details className="game">
      <summary>
        {portrait && <img className="portrait" src={teams.mediaAddress(teamId, portrait.file)} alt="" />}
        <strong>{character.name}</strong>
        <span className="quiet">{players ? t`joué par ${players}` : t`sans joueur`}</span>
      </summary>
      {!pack && <p className="quiet">{t`Importe le pack de ce jeu pour lire la fiche.`}</p>}
      {pack && (
        <dl className="character">
          {pack.kinds && kind && (
            <div>
              <dt>{say(pack.kinds.name)}</dt>
              <dd>{say(kind.name)}</dd>
            </div>
          )}
          {pack.gauges.map((gauge) => (
            <div key={gauge.id}>
              <dt>{say(gauge.name)}</dt>
              <dd>{gaugeText(gauge, character.gauges[gauge.id], kind?.start?.[gauge.id])}</dd>
            </div>
          ))}
          {pack.traits.map((group) => {
            const filled = group.traits.filter((trait) => trait.id in character.traits);
            return (
              filled.length > 0 && (
                <div key={group.id}>
                  <dt>{say(group.name)}</dt>
                  <dd>{filled.map((trait) => `${say(trait.name)} ${character.traits[trait.id]}`).join(', ')}</dd>
                </div>
              )
            );
          })}
          {(pack.lists ?? []).map((list) => {
            const entries = character.lists?.[list.id] ?? [];
            return (
              entries.length > 0 && (
                <div key={list.id}>
                  <dt>{say(list.name)}</dt>
                  {entries.map((entry) => (
                    <dd key={entry.id}>
                      {entry.name} <span className="quiet">{entryText(pack, list, entry.values)}</span>
                    </dd>
                  ))}
                </div>
              )
            );
          })}
        </dl>
      )}
      {character.medias && <Medias teamId={teamId} medias={character.medias} />}
    </details>
  );
}

/** Pictures, then sounds. They are added and removed on the table. */
function Medias({ teamId, medias }: { teamId: string; medias: TeamMedia[] }) {
  const pictures = medias.filter((media) => media.kind === 'image');
  const sounds = medias.filter((media) => media.kind === 'sound');
  return (
    <div className="team-medias">
      {pictures.map((media) => (
        <a key={media.id} href={teams.mediaAddress(teamId, media.file)} target="_blank" rel="noreferrer">
          <img src={teams.mediaAddress(teamId, media.file)} alt={media.name} loading="lazy" />
        </a>
      ))}
      {sounds.map((media) => (
        <figure key={media.id}>
          <figcaption>{media.name}</figcaption>
          <audio src={teams.mediaAddress(teamId, media.file)} controls preload="none" aria-label={media.name} />
        </figure>
      ))}
    </div>
  );
}

function Copy({ team }: { team: Team }) {
  const [, navigate] = useLocation();
  const [confirming, setConfirming] = useState(false);
  const [problem, setProblem] = useState('');

  const remove = async () => {
    try {
      await teams.remove(team.id);
      navigate('/teams');
    } catch (error) {
      setProblem(reasonOf(error));
    }
  };

  return (
    <section className="panel">
      <h2>{t`Copie de sauvegarde`}</h2>
      <p>{t`Le fichier se donne à une table avec « Importer une équipe » : la tienne si elle a perdu ses données, ou celle d’un ami.`}</p>
      <a href={teams.fileAddress(team.id)} download className="button">
        {t`Télécharger l’équipe`}
      </a>
      {confirming ? (
        <div className="notice" role="alert">
          <p>{t`Retirer « ${team.name} » de l’atelier ? Elle reste sur la table, qui la renverra après la prochaine partie.`}</p>
          <button className="danger" onClick={() => void remove()}>
            {t`Retirer`}
          </button>
          <button onClick={() => setConfirming(false)}>{t`Garder`}</button>
          {problem && <p>{problem}</p>}
        </div>
      ) : (
        <button className="danger start" onClick={() => setConfirming(true)}>
          {t`Retirer de l’atelier`}
        </button>
      )}
    </section>
  );
}
