import { Fragment } from 'react';
import { Pawn, StateIcon } from './Pawn';
import type { ShownMap } from './types';
import { t } from '../i18n';

/** More would not fit beside the map. */
const MAX_SHOWN = 8;

/** Who acts after whom, on the common screen. In a large fight, those who act soon. */
export function TurnOrder({ map: { tokens, fight } }: { map: ShownMap }) {
  if (!fight) return null;
  const all = fight.order.map((id) => tokens.find((token) => token.id === id)).filter((token) => token !== undefined);
  const active = all.findIndex((token) => token.id === fight.activeId);
  const first = Math.max(0, Math.min(active - 1, all.length - MAX_SHOWN));
  const shown = all.slice(first, first + MAX_SHOWN);
  return (
    <section className="turn-order" aria-label={t`Ordre de tour`}>
      <h2>{t`Round ${fight.round}`}</h2>
      <ol start={first + 1}>
        {shown.map((token) => (
          <li key={token.id} aria-current={token.id === fight.activeId ? 'true' : undefined}>
            <Pawn {...token} states={[]} />
            <span>{token.name}</span>
            {token.states.length > 0 && (
              <span className="turn-states">
                {token.states.map((state) => (
                  <Fragment key={state.id}>
                    <StateIcon state={state} />
                    {state.left !== undefined && <b>{state.left}</b>}
                  </Fragment>
                ))}
              </span>
            )}
          </li>
        ))}
      </ol>
      {all.length > first + MAX_SHOWN && <p>{t`et ${all.length - first - MAX_SHOWN} de plus`}</p>}
    </section>
  );
}
