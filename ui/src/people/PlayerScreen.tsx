import { useState } from 'react';
import { GaugeTile } from '../characters/GaugeTile';
import { RollPanel } from '../characters/RollPanel';
import { RollResult } from '../characters/RollResult';
import { SheetEditor, type SheetActions } from '../characters/SheetEditor';
import type { RollAnswer, SheetState } from '../characters/types';
import { choicesOf, say, signed, useSystem } from '../characters/useSystem';
import { leave } from './api';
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

/** The phone of a player: the state of the character, the rolls, and what happens at the table. */
export function PlayerScreen({ me, room, sheet: { system: address, sheet }, ask, problem, onLeft }: Props) {
  const [tab, setTab] = useState<'rolls' | 'sheet' | 'table'>('rolls');
  const [rollId, setRollId] = useState<string | null>(null);
  const system = useSystem(address);
  const { playing, scene, screen, present, rolls } = room;
  const ready = playing !== null && system && sheet;
  const roll = ready ? system.rolls.find((one) => one.id === rollId) : undefined;

  const actions: SheetActions = {
    rename: (name) => void ask('RenameCharacter', name),
    setTrait: (id, value) => void ask('SetTrait', id, value),
    setGauge: (id, state) => void ask('SetGauge', id, state),
  };

  const table = (
    <>
      {playing === null && <p>{t`La partie va bientôt commencer.`}</p>}
      {playing !== null && screen !== 'black' && scene && <h2>{scene.title}</h2>}
      {playing && !address && <p className="vg-quiet">{t`Cette campagne n'a pas de système de jeu, donc pas de fiches ni de jets.`}</p>}
      {rolls.length > 0 && <h3>{t`Derniers jets`}</h3>}
      {rolls.map((one) => (
        <RollResult key={one.id} {...one} />
      ))}
      <p>{t`À table : ${present.join(', ')}`}</p>
      <button type="button" className="vg-link" onClick={() => void leave().then(onLeft, () => {})}>
        {t`Ce n'est pas moi`}
      </button>
    </>
  );

  return (
    <div className="player vg">
      <header className="vg-hero">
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
      </header>
      <main>
        {problem && <p className="notice">{problem}</p>}
        {!ready && table}
        {ready && roll && (
          <RollPanel
            key={roll.id}
            system={system}
            sheet={sheet}
            roll={roll}
            throwDice={(request) => ask<RollAnswer>('Roll', request)}
            onClose={() => setRollId(null)}
          />
        )}
        {ready && !roll && (
          <>
            {sheet.ask && (
              <div className="vg-ask">
                <span>
                  {t`Le MJ demande`}
                  <br />
                  <strong>{sheet.ask.name}</strong>
                </span>
                <button type="button" className="vg-button" onClick={() => setRollId(sheet.ask!.rollId)}>
                  {t`Lancer`}
                </button>
              </div>
            )}
            <div className="gauges">
              {system.gauges.map((gauge) => (
                <GaugeTile
                  key={gauge.id}
                  gauge={gauge}
                  state={sheet.gauges[gauge.id]}
                  onChange={(state) => actions.setGauge(gauge.id, state)}
                />
              ))}
            </div>
            <div className="vg-segments" role="group" aria-label={t`Rubriques de la fiche`}>
              <button type="button" className="vg-button" aria-pressed={tab === 'rolls'} onClick={() => setTab('rolls')}>
                {t`Jets`}
              </button>
              <button type="button" className="vg-button" aria-pressed={tab === 'sheet'} onClick={() => setTab('sheet')}>
                {t`Fiche`}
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
            {tab === 'sheet' && <SheetEditor system={system} sheet={sheet} actions={actions} />}
            {tab === 'table' && table}
          </>
        )}
      </main>
    </div>
  );
}

const partsOf = (system: Parameters<typeof choicesOf>[0], add: (string | string[])[]) =>
  add
    .map((part) => choicesOf(system, part))
    .map((choice) => choice.only?.name ?? choice.groups.map((group) => say(group.name)).join(' / '))
    .join(' + ');
