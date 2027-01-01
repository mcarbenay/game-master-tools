import { useEffect, useRef, useState } from 'react';
import { simplify } from '../ambiance/search';
import type { Send } from '../ambiance/useRemote';
import type { RoomState } from '../people/types';
import type { LoreEntry, SessionTexts } from '../table/types';
import { Medias } from '../teams/Medias';
import type { Media } from '../teams/types';
import { Markdown } from './Markdown';
import { readable } from './mentions';
import { linesOf, type CampaignTextsView } from './useCampaignTexts';
import { locale, t } from '../i18n';

const typeNames: Record<LoreEntry['type'], string> = { pnj: t`PNJ`, lieu: t`Lieu`, groupe: t`Groupe`, secret: t`Secret` };

const byName = (a: LoreEntry, b: LoreEntry) => a.name.localeCompare(b.name, locale);

const searchable = (entry: LoreEntry) => simplify(`${entry.name} ${readable(entry.text)} ${entry.acting}`);

interface Props {
  texts: CampaignTextsView;
  /** Whether a campaign is being played, and not the sounds of the table alone. */
  playing: boolean;
  /** null: the scenario itself. */
  selectedId: string | null;
  onSelect: (id: string | null) => void;
  /** The picture on the common screen. */
  shown: RoomState['picture'];
  send: Send;
}

export function UniverseZone({ texts, playing, selectedId, onSelect, shown, send }: Props) {
  const { content, here, lore, problem } = texts;
  const [search, setSearch] = useState('');
  const sheet = useRef<HTMLDivElement>(null);

  // On a phone, the sheet is under the list. This also covers a link touched in a text.
  useEffect(() => {
    if (selectedId) sheet.current?.scrollIntoView({ block: 'nearest' });
  }, [selectedId]);

  const wanted = simplify(search.trim());
  const found = (content?.lore ?? []).filter((entry) => searchable(entry).includes(wanted)).sort(byName);
  const elsewhere = found.filter((entry) => !here.includes(entry));
  const groups = [
    { label: t`Dans cette scène`, entries: found.filter((entry) => here.includes(entry)) },
    { label: t`Autres PNJ`, entries: elsewhere.filter((entry) => entry.type === 'pnj') },
    { label: t`Lieux, groupes et secrets`, entries: elsewhere.filter((entry) => entry.type !== 'pnj') },
  ].filter((group) => group.entries.length > 0);
  const selected = lore.get(selectedId ?? '') ?? null;

  return (
    <section className="zone-body" aria-labelledby="zone-title">
      <div className="zone-head">
        <h2 id="zone-title">{t`Univers et PNJ`}</h2>
        <input
          type="search"
          className="vg-input"
          aria-label={t`Chercher un nom ou un mot`}
          placeholder={t`Chercher un nom ou un mot`}
          value={search}
          disabled={!content}
          onChange={(event) => setSearch(event.target.value)}
        />
      </div>
      {problem && <p className="notice">{problem}</p>}
      {!playing && <p>{t`Aucune campagne en cours. Les fiches viennent de la campagne lancée depuis l’accueil.`}</p>}
      {content && (
        <div className="zone-columns">
          <div className="stack">
            <div className="stack entry-list">
              {!wanted && content.session && (
                <div className="stack-tight">
                  <h3 className="label">{t`Session en cours`}</h3>
                  <button
                    type="button"
                    className="vg-item"
                    aria-current={selected === null || undefined}
                    onClick={() => onSelect(null)}
                  >
                    <strong>{t`Le scénario`}</strong>
                    <span className="vg-quiet">{content.session.name}</span>
                  </button>
                </div>
              )}
              {groups.map((group) => (
                <div key={group.label} className="stack-tight">
                  <h3 className="label">{group.label}</h3>
                  {group.entries.map((entry) => (
                    <button
                      key={entry.id}
                      type="button"
                      className="vg-item"
                      aria-current={entry === selected || undefined}
                      onClick={() => onSelect(entry.id)}
                    >
                      <strong>{entry.name}</strong>
                      <span className="vg-quiet">{typeNames[entry.type]}</span>
                    </button>
                  ))}
                </div>
              ))}
              {groups.length === 0 && (
                <p className="vg-quiet">{wanted ? t`Rien trouvé.` : t`Aucune fiche dans cette campagne.`}</p>
              )}
            </div>
            <fieldset className="input-row" disabled>
              <input className="vg-input" aria-label={t`Nom du PNJ improvisé`} placeholder={t`PNJ improvisé : son nom`} />
              <button type="button" className="vg-button">
                {t`Ajouter`}
              </button>
            </fieldset>
          </div>
          <div ref={sheet} className="card entry-sheet">
            {selected ? (
              <EntrySheet key={selected.id} entry={selected} lore={lore} onEntry={onSelect} shown={shown} send={send} />
            ) : (
              <ScenarioSheet session={content.session} lore={lore} onEntry={onSelect} />
            )}
            <fieldset disabled>
              <label className="vg-field">
                {t`Notes de la partie`}
                <textarea className="vg-input" rows={2} placeholder={t`Ce qui s’est dit, ce qui a changé`} />
              </label>
            </fieldset>
          </div>
        </div>
      )}
    </section>
  );
}

interface SheetProps {
  lore: Map<string, LoreEntry>;
  onEntry: (id: string) => void;
}

function ScenarioSheet({ session, ...links }: SheetProps & { session: SessionTexts | null }) {
  if (!session) return <p className="vg-quiet">{t`Choisis une fiche.`}</p>;
  return (
    <>
      <div>
        <h3>{t`Le scénario`}</h3>
        <p className="vg-quiet">{session.name}</p>
      </div>
      {session.truth.trim() ? (
        <Markdown text={session.truth} {...links} />
      ) : (
        <p className="vg-quiet">{t`Rien d’écrit pour l’instant.`}</p>
      )}
      <Part title={t`Ce que les joueurs savent`} text={session.knownToPlayers} />
      <Part title={t`Intention`} text={session.intention} />
    </>
  );
}

function EntrySheet({ entry, shown, send, ...links }: SheetProps & Pick<Props, 'shown' | 'send'> & { entry: LoreEntry }) {
  const rolls = linesOf(entry.rolls);
  const addressOf = (id: string) => `/table/entries/${entry.id}/images/${id}`;
  const images = (entry.imageIds ?? []).map(
    (id, index): Media => ({ id, kind: 'image', name: index === 0 ? entry.name : `${entry.name} ${index + 1}`, address: addressOf(id), seconds: null, portrait: false }),
  );
  const shownId = shown?.image.startsWith('/room/picture?v=') ? shown.image.split('=')[1] : null;
  return (
    <>
      <div>
        <h3>{entry.name}</h3>
        <p className="vg-quiet">
          {typeNames[entry.type]}, {entry.knownToPlayers ? t`nom connu des joueurs` : t`inconnu des joueurs`}
        </p>
      </div>
      {images.length > 0 && (
        <Medias
          medias={images}
          owner={entry.name}
          show={{
            address: shownId && addressOf(shownId),
            focused: shown?.focused ?? false,
            toggle: (id, on) => void (on ? send('HidePicture') : send('ShowEntryPicture', entry.id, id)),
            focus: (focused) => void send('FocusPicture', focused),
          }}
        />
      )}
      {entry.text.trim() ? (
        <Markdown text={entry.text} {...links} />
      ) : (
        <p className="vg-quiet">{t`Rien d’écrit pour l’instant.`}</p>
      )}
      {entry.type === 'pnj' && (
        <>
          <Part title={t`Comment le jouer`} text={entry.acting} />
          {rolls.length > 0 && (
            <div className="stack-tight">
              <h4 className="label">{t`Jets utiles`}</h4>
              <ul className="rolls">
                {rolls.map((roll, index) => (
                  <li key={index}>{roll}</li>
                ))}
              </ul>
            </div>
          )}
          <fieldset className="stack-tight" disabled>
            <span className="vg-quiet">{t`Envers les joueurs`}</span>
            <div className="vg-group">
              {[t`Hostile`, t`Méfiant`, t`Neutre`, t`Favorable`].map((mood) => (
                <button key={mood} type="button" className="vg-button">
                  {mood}
                </button>
              ))}
            </div>
          </fieldset>
        </>
      )}
    </>
  );
}

function Part({ title, text }: { title: string; text: string }) {
  if (!text.trim()) return null;
  return (
    <div className="stack-tight">
      <h4 className="label">{title}</h4>
      <p className="written">{text}</p>
    </div>
  );
}
