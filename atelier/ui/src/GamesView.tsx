import { Link } from 'wouter';
import type { Scene } from './api';
import { Dial } from './Dial';
import { inOrder, sceneAddress } from './scenario';
import { TeamJournal } from './TeamJournal';
import { playedScenes, progressIn, type Team } from './teams';
import type { CampaignContent } from './useCampaignContent';
import { useTeamsOf } from './useTeams';
import { locale, t } from './i18n';

const day = new Intl.DateTimeFormat(locale, { dateStyle: 'long' });

interface Props {
  id: string;
  root: string;
  content: CampaignContent;
}

/** How far each team went in the campaign, and what happened there. */
export function GamesView({ id, root, content }: Props) {
  const { loading, value: teams } = useTeamsOf(id);
  const sessions = inOrder(content.sessions.documents);
  return (
    <main className="sheet">
      <h1>{t`Parties jouées`}</h1>
      {loading === 'waiting' && <p>{t`Chargement…`}</p>}
      {loading === 'failed' && !teams && <p role="alert">{t`Le serveur ne répond pas.`}</p>}
      {teams?.length === 0 && (
        <p>{t`Aucune équipe n’a encore joué cette campagne. Sa progression arrivera ici de la table, après la première partie.`}</p>
      )}
      {teams?.map((team) => (
        <section key={team.id} className="exchange">
          <div className="standing">
            <h2>
              <Link href={`/teams/${team.id}`}>{team.name}</Link>
            </h2>
            <p>{team.characters.map((character) => character.name).join(', ')}</p>
            {sessions.length > 0 && (
              <Dial sessions={progressIn(sessions, content.scenes.documents, playedScenes(team.journal))} root={root} />
            )}
          </div>
          <Progress team={team} root={root} content={content} />
          <h3>{t`Journal`}</h3>
          <TeamJournal journal={team.journal} campaignId={id} />
        </section>
      ))}
    </main>
  );
}

function Progress({ team, root, content }: { team: Team; root: string; content: CampaignContent }) {
  const played = playedScenes(team.journal);
  const row = (scene: Scene) => {
    const at = played.get(scene.id);
    return (
      <li key={scene.id} data-played={at !== undefined}>
        <Link href={sceneAddress(root, scene)}>{scene.name}</Link>{' '}
        <span className="quiet">{at ? t`jouée le ${day.format(new Date(at))}` : t`pas encore jouée`}</span>
      </li>
    );
  };
  const steps = inOrder(content.scenes.documents.filter((scene) => scene.sessionId === null && played.has(scene.id)));

  return (
    <div className="progress">
      {inOrder(content.sessions.documents).map((session) => {
        const scenes = inOrder(content.scenes.documents.filter((scene) => scene.sessionId === session.id));
        const done = scenes.filter((scene) => played.has(scene.id)).length;
        return (
          <details key={session.id} open={done > 0 && done < scenes.length}>
            <summary>
              <strong>{session.name}</strong> <span className="quiet">{t`scènes jouées : ${done} sur ${scenes.length}`}</span>
            </summary>
            <ul>{scenes.map(row)}</ul>
          </details>
        );
      })}
      {steps.length > 0 && (
        <details>
          <summary>
            <strong>{t`Étapes génériques`}</strong>
          </summary>
          <ul>{steps.map(row)}</ul>
        </details>
      )}
    </div>
  );
}
