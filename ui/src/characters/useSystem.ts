import { useEffect, useState } from 'react';
import { language } from '../i18n';
import type { CharacterSheet, LocalText, RollRule, SystemPack } from './types';

const RETRY_MS = 3000;

export const say = (text: LocalText) => (typeof text === 'string' ? text : text[language]);

/** Reads the rules of the game. The address changes with the pack. */
export function useSystem(address: string | null) {
  const [read, setRead] = useState<{ address: string; system: SystemPack } | null>(null);

  useEffect(() => {
    if (!address) return;
    let left = false;
    let timer: number | undefined;
    const load = async () => {
      try {
        const answer = await fetch(address);
        if (!answer.ok) throw new Error();
        const system = (await answer.json()) as SystemPack;
        if (!left) setRead({ address, system });
      } catch {
        if (!left) timer = window.setTimeout(load, RETRY_MS);
      }
    };
    void load();
    return () => {
      left = true;
      window.clearTimeout(timer);
    };
  }, [address]);

  return read && read.address === address ? read.system : null;
}

/** The traits that fit a part of a roll. A single one is not a choice. */
export function choicesOf(system: SystemPack, part: string | string[]) {
  const from = typeof part === 'string' ? [part] : part;
  const groups = system.traits.filter((group) => from.includes(group.id));
  if (groups.length > 0) return { groups, only: null };
  const id = from[0];
  const named = [...system.traits.flatMap((group) => group.traits), ...system.gauges].find((one) => one.id === id);
  return { groups: [], only: { id, name: named ? say(named.name) : id } };
}

/** The gauges that are of use to this character. */
export const gaugesOf = (system: SystemPack, sheet: CharacterSheet) =>
  system.gauges.filter((gauge) => !gauge.for || sheet.traits[gauge.for] > 0 || sheet.gauges[gauge.id].value > 0);

export const ruleHolds = (rule: RollRule, sheet: CharacterSheet) => !rule.when || sheet.traits[rule.when.trait] <= rule.when.atMost;

/** What changes a roll, given the traits picked for it. */
export const rulesOf = (system: SystemPack, sheet: CharacterSheet, rollId: string, picks: string[]) =>
  (system.rules ?? []).filter(
    (rule) => rule.for?.some((id) => id === rollId || picks.includes(id)) && !rule.except?.includes(rollId) && ruleHolds(rule, sheet),
  );

export const signed = (value: number) => (value > 0 ? `+${value}` : value < 0 ? `−${-value}` : '0');
