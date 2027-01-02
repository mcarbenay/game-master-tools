import { useState } from 'react';
import type { FoundLamp, LightsState } from '../ambiance/types';
import type { Ask, Send } from '../ambiance/useRemote';
import { LampRow } from './LampRow';
import { t } from '../i18n';

/** Which WLED controllers light the table. */
export function LampSettings({ lights, send, ask }: { lights: LightsState; send: Send; ask: Ask }) {
  const [found, setFound] = useState<FoundLamp[] | null>(null);
  const [searching, setSearching] = useState(false);
  const [address, setAddress] = useState('');

  const search = async () => {
    setSearching(true);
    setFound(await ask<FoundLamp[]>('FindLamps'));
    setSearching(false);
  };
  const add = async (wanted: string) => {
    const added = await send('AddLamp', wanted);
    if (added) {
      const left = found?.filter((lamp) => lamp.address !== wanted);
      setFound(left?.length ? left : null);
    }
    return added;
  };

  return (
    <>
      <p className="vg-quiet">{t`Les lampes WLED de la table, et le rôle de chacune. L'éclairage d'ambiance suit les scènes, puis tout revient comme avant à la fin de la partie.`}</p>
      {lights.lamps.length > 0 && (
        <ul className="people lamps">
          {lights.lamps.map((lamp) => (
            <LampRow key={lamp.id} lamp={lamp} glow={lights.on ? (lights.light?.color ?? null) : null} send={send} />
          ))}
        </ul>
      )}
      <div className="lamp-adding">
        <button type="button" className="vg-button" disabled={searching} onClick={() => void search()}>
          {searching ? t`Recherche…` : t`Chercher des lampes`}
        </button>
        <form
          className="lamp-address"
          onSubmit={(event) => {
            event.preventDefault();
            void add(address).then((added) => added && setAddress(''));
          }}
        >
          <label className="vg-field">
            {t`Ou son adresse`}
            <input
              className="vg-input"
              value={address}
              placeholder="192.168.1.50"
              autoCapitalize="none"
              autoCorrect="off"
              spellCheck={false}
              onChange={(event) => setAddress(event.target.value)}
            />
          </label>
          <button type="submit" className="vg-button" disabled={!address.trim()}>
            {t`Ajouter`}
          </button>
        </form>
      </div>
      <div role="status">
        {found?.length === 0 && (
          <p className="vg-quiet">{t`Aucune nouvelle lampe trouvée. Elle doit être sur le même réseau que la table ; sinon, écris son adresse.`}</p>
        )}
        {found && found.length > 0 && (
          <ul className="people">
            {found.map((lamp) => (
              <li key={lamp.address}>
                <span>
                  {lamp.name} <span className="vg-quiet">{lamp.address}</span>
                </span>
                <button
                  type="button"
                  className="vg-button"
                  aria-label={t`Ajouter ${lamp.name}`}
                  onClick={() => void add(lamp.address)}
                >
                  {t`Ajouter`}
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </>
  );
}
