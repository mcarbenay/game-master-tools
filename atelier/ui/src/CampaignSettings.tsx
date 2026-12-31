import { useState } from 'react';
import { useLocation } from 'wouter';
import type { Campaign, GameSystem, LoreEntry } from './api';
import type { Entry } from './documentStore';
import { SaveProblem, useAttempt } from './feedback';
import { GAMES } from './labels';
import { campaigns } from './stores';
import { ExportCampaign } from './ExportCampaign';
import { TextEditor } from './TextEditor';
import type { CampaignMedias } from './useCampaignMedias';

interface Props {
  campaign: Entry<Campaign>;
  lore: LoreEntry[];
  medias: CampaignMedias;
  root: string;
}

export function CampaignSettings({ campaign, lore, medias, root }: Props) {
  const { document } = campaign;
  const [, navigate] = useLocation();
  const [confirming, setConfirming] = useState(false);
  const [failed, attempt] = useAttempt();
  const edit = (changes: Partial<Campaign>) => campaigns.edit(document.id, changes);

  const remove = () =>
    attempt(async () => {
      await campaigns.remove(document.id);
      navigate('/');
    });

  return (
    <main className="sheet">
      <h1>Présentation</h1>
      <SaveProblem store={campaigns} entry={campaign} />
      <div className="row">
        <label className="grow">
          Nom de la campagne
          <input value={document.name} maxLength={200} onChange={(event) => edit({ name: event.target.value })} />
        </label>
        <label>
          Jeu
          <select value={document.game} onChange={(event) => edit({ game: event.target.value as GameSystem })}>
            {Object.entries(GAMES).map(([id, label]) => (
              <option key={id} value={id}>
                {label}
              </option>
            ))}
          </select>
        </label>
      </div>
      <TextEditor
        label="De quoi parle la campagne"
        initialText={document.text}
        lore={lore}
        onChange={(text) => edit({ text })}
        onOpen={(id) => navigate(`${root}/univers?fiche=${id}`)}
      />
      <ExportCampaign campaign={document} medias={medias.entries.map((entry) => entry.document)} />
      {confirming ? (
        <div className="notice" role="alert">
          <p>Supprimer la campagne « {document.name} » et ses {lore.length} fiches ?</p>
          <button className="danger" onClick={remove}>
            Supprimer
          </button>
          <button onClick={() => setConfirming(false)}>Garder</button>
          {failed && <p>Le serveur ne répond pas. Rien n’a été supprimé.</p>}
        </div>
      ) : (
        <button className="danger start" onClick={() => setConfirming(true)}>
          Supprimer la campagne
        </button>
      )}
    </main>
  );
}
