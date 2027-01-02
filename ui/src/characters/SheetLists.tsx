import { useState } from 'react';
import { t } from '../i18n';
import type { CharacterSheet, EntryField, EntryList, SheetEntry, SystemPack } from './types';
import { say } from './useSystem';

export interface ListActions {
  /** Without an id, the line is a new one. Tells whether it was saved. */
  setEntry: (list: string, entry: SheetEntry) => Promise<boolean>;
  removeEntry: (list: string, id: string) => void;
}

interface Props {
  system: SystemPack;
  sheet: CharacterSheet;
  actions: ListActions;
}

/** What is written in words on a sheet: weapons, contacts… */
export function SheetLists({ system, sheet, actions }: Props) {
  return (system.lists ?? []).map((list) => (
    <Entries key={list.id} list={list} entries={sheet.lists[list.id] ?? []} system={system} actions={actions} />
  ));
}

function Entries({ list, entries, system, actions }: { list: EntryList; entries: SheetEntry[]; system: SystemPack; actions: ListActions }) {
  /** Id of the line being written, empty for a new one. */
  const [editing, setEditing] = useState<string | null>(null);
  const form = (entry?: SheetEntry) => (
    <EntryForm
      key={entry?.id ?? ''}
      list={list}
      entry={entry}
      system={system}
      onSave={async (next) => (await actions.setEntry(list.id, next)) && setEditing(null)}
      onRemove={() => {
        if (entry) actions.removeEntry(list.id, entry.id);
        setEditing(null);
      }}
      onCancel={() => setEditing(null)}
    />
  );

  return (
    <details>
      <summary>{entries.length > 0 ? `${say(list.name)} (${entries.length})` : say(list.name)}</summary>
      <div className="stack-tight">
        {entries.map((entry) =>
          editing === entry.id ? (
            form(entry)
          ) : (
            <div key={entry.id} className="sheet-entry">
              <span>
                <strong>{entry.name}</strong>
                {(list.fields ?? [])
                  .filter((field) => entry.values[field.id] && field.type !== 'boxes')
                  .map((field) => (
                    <span key={field.id} className="vg-quiet">{t`${say(field.name)} : ${valueText(system, field, entry.values[field.id])}`}</span>
                  ))}
                {(list.fields ?? [])
                  .filter((field) => field.type === 'boxes')
                  .map((field) => (
                    <LineBoxes
                      key={field.id}
                      field={field}
                      entry={entry}
                      onTick={(count) => void actions.setEntry(list.id, { ...entry, values: { ...entry.values, [field.id]: String(count) } })}
                    />
                  ))}
              </span>
              <button type="button" className="vg-link" aria-label={t`Modifier ${entry.name}`} onClick={() => setEditing(entry.id)}>
                {t`Modifier`}
              </button>
            </div>
          ),
        )}
        {editing === '' ? (
          form()
        ) : (
          <button type="button" className="vg-button" aria-label={t`Ajouter : ${say(list.name)}`} onClick={() => setEditing('')}>
            {t`Ajouter`}
          </button>
        )}
      </div>
    </details>
  );
}

/** Boxes ticked on the line itself: pressing the last ticked one clears it. */
function LineBoxes({ field, entry, onTick }: { field: EntryField; entry: SheetEntry; onTick: (count: number) => void }) {
  const count = Number(entry.values[field.id] ?? 0);
  const over = field.over?.reduce((sum, id) => sum + Number(entry.values[id] ?? 0), 0);
  const name = say(field.name);
  return (
    <span className="line-boxes" role="group" aria-label={name}>
      <span className="vg-quiet">{over === undefined ? name : t`${name}, plus de ${over}`}</span>
      {Array.from({ length: field.max ?? 0 }, (_, index) => (
        <button
          key={index}
          type="button"
          aria-pressed={index < count}
          aria-label={t`${name}, case ${index + 1}`}
          onClick={() => onTick(index + 1 === count ? index : index + 1)}
        />
      ))}
    </span>
  );
}

/** The name of a trait, or what was written. */
function valueText(system: SystemPack, field: EntryField, value: string) {
  const trait = field.type === 'trait' && system.traits.flatMap((group) => group.traits).find((one) => one.id === value);
  return trait ? say(trait.name) : value;
}

interface FormProps {
  list: EntryList;
  entry?: SheetEntry;
  system: SystemPack;
  onSave: (entry: SheetEntry) => Promise<unknown>;
  onRemove: () => void;
  onCancel: () => void;
}

function EntryForm({ list, entry, system, onSave, onRemove, onCancel }: FormProps) {
  const [name, setName] = useState(entry?.name ?? '');
  const [values, setValues] = useState(entry?.values ?? {});
  const [busy, setBusy] = useState(false);

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    setBusy(true);
    await onSave({ id: entry?.id ?? '', name, values });
    setBusy(false);
  };

  return (
    <form className="stack-tight entry-form" onSubmit={(event) => void save(event)}>
      <label className="vg-field">
        {say(list.name)}
        <input className="vg-input" value={name} maxLength={500} autoFocus onChange={(event) => setName(event.target.value)} />
      </label>
      {(list.fields ?? []).filter((field) => field.type !== 'boxes').map((field) => {
        const value = values[field.id] ?? '';
        const change = (next: string) => setValues({ ...values, [field.id]: next });
        return (
          <label key={field.id} className="vg-field">
            {say(field.name)}
            {field.type === 'trait' ? (
              <select className="vg-input" value={value} onChange={(event) => change(event.target.value)}>
                <option value="">—</option>
                {system.traits
                  .filter((group) => field.from?.includes(group.id))
                  .map((group) => (
                    <optgroup key={group.id} label={say(group.name)}>
                      {group.traits.map((trait) => (
                        <option key={trait.id} value={trait.id}>
                          {say(trait.name)}
                        </option>
                      ))}
                    </optgroup>
                  ))}
              </select>
            ) : (
              <input
                className="vg-input"
                type={field.type === 'number' ? 'number' : 'text'}
                min={0}
                max={field.max ?? undefined}
                maxLength={500}
                value={value}
                onChange={(event) => change(event.target.value)}
              />
            )}
          </label>
        );
      })}
      <div className="actions">
        <button type="submit" className="vg-button is-primary" disabled={busy || !name.trim()}>
          {t`Enregistrer`}
        </button>
        {entry && (
          <button type="button" className="vg-button is-danger" onClick={onRemove}>
            {t`Retirer`}
          </button>
        )}
        <button type="button" className="vg-link" onClick={onCancel}>
          {t`Annuler`}
        </button>
      </div>
    </form>
  );
}
