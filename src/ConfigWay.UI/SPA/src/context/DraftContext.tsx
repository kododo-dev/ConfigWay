import React, { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import { useShell } from '@kododo-dev/way-shell';
import { ApiError, saveSettings } from '../api/api';
import { useSections } from './SectionsContext';
import { useI18n } from '../i18n/I18nContext';
import {
  buildDraftFromSections, collectFields, getChangedSettings, SENSITIVE_MASK, SENSITIVE_PENDING_RESET, SENSITIVE_RESET,
} from '../utils/settings';
import type { ResetPatch } from '../utils/settings';

interface DraftContextValue {
  draft: Record<string, string>;
  /** Full keys of the values that differ from what is saved. */
  changedKeys: Set<string>;
  saving: boolean;
  saveErrors: string[];
  /** The search on the settings pages; it also narrows the menu. */
  search: string;
  setSearch: (value: string) => void;
  change: (key: string, value: string) => void;
  patch: (changes: Record<string, string>) => void;
  remove: (keys: string[]) => void;
  reset: (patch: ResetPatch) => void;
  discard: () => void;
  save: () => Promise<void>;
}

const DraftContext = createContext<DraftContextValue | null>(null);

/**
 * The edits of all sections, kept while the user moves between the pages and saved together. The menu shows which
 * sections have some.
 */
export const DraftProvider = ({ children }: { children: React.ReactNode }) => {
  const { sections, reload } = useSections();
  const { api } = useShell();
  const { t } = useI18n();

  const [draft, setDraft] = useState<Record<string, string>>({});
  const [keysToDelete, setKeysToDelete] = useState<string[]>([]);
  const [saving, setSaving] = useState(false);
  const [saveErrors, setSaveErrors] = useState<string[]>([]);
  const [search, setSearch] = useState('');
  // Saved, but the settings could not be loaded again: the draft as saved is what the store has until they are, and
  // the next save sends only what changed since.
  const [savedDraft, setSavedDraft] = useState<Record<string, string> | null>(null);

  const discard = useCallback(() => {
    setDraft(buildDraftFromSections(sections));
    setKeysToDelete([]);
    setSaveErrors([]);
    setSavedDraft(null);
  }, [sections]);

  // What the server sent is the starting point again, e.g. after saving or loading again.
  // eslint-disable-next-line react-hooks/set-state-in-effect
  useEffect(discard, [discard]);

  const patch = useCallback((changes: Record<string, string>) => {
    setDraft(prev => {
      const next = { ...prev };
      for (const [k, v] of Object.entries(changes)) {
        if (v === '__DELETE__') delete next[k];
        else next[k] = v;
      }
      return next;
    });
    setSaveErrors([]);
  }, []);

  const change = useCallback((key: string, value: string) => {
    patch({ [key]: value });
    if (value !== '__DELETE__') setKeysToDelete(prev => prev.filter(k => k !== key));
  }, [patch]);

  const remove = useCallback((keys: string[]) => {
    setKeysToDelete(prev => [...new Set([...prev, ...keys])]);
    setSaveErrors([]);
  }, []);

  const reset = useCallback(({ keysToDelete: keys, draftPatch }: ResetPatch) => {
    remove(keys);
    patch(draftPatch);
  }, [patch, remove]);

  const original = useMemo(
    () => sections.reduce<Record<string, string | null>>((acc, s) => Object.assign(acc, collectFields(s, s.key)), {}),
    [sections]
  );

  const changedKeys = useMemo(() => new Set(savedDraft
    ? [...keysToDelete, ...changedSinceSave(savedDraft, draft)]
    : [
      ...keysToDelete,
      ...Object.entries(original).filter(([k, v]) => draft[k] !== (v === SENSITIVE_MASK ? SENSITIVE_RESET : v ?? '')).map(([k]) => k),
      ...Object.keys(draft).filter(k => !(k in original)),
    ]), [draft, keysToDelete, original, savedDraft]);

  const save = useCallback(async () => {
    setSaveErrors([]);
    const changed = savedDraft
      ? changedSinceSave(savedDraft, draft)
        .filter(k => k in draft && !keysToDelete.includes(k))
        .filter(k => draft[k] !== SENSITIVE_RESET && draft[k] !== SENSITIVE_PENDING_RESET)
        .map(k => ({ key: k, value: draft[k] === '' ? null : draft[k] }))
      : getChangedSettings(original, draft, new Set(keysToDelete));
    if (changed.length === 0 && keysToDelete.length === 0) return;

    setSaving(true);
    try {
      await saveSettings(api, changed, keysToDelete);
      if (!(await reload())) {
        setSavedDraft(draft);
        setKeysToDelete([]);
      }
    } catch (e) {
      setSaveErrors(e instanceof ApiError ? e.messages : [e instanceof Error ? e.message : t.unexpectedError]);
    } finally {
      setSaving(false);
    }
  }, [api, draft, keysToDelete, original, reload, savedDraft, t]);

  return (
    <DraftContext.Provider value={{ draft, changedKeys, saving, saveErrors, search, setSearch, change, patch, remove, reset, discard, save }}>
      {children}
    </DraftContext.Provider>
  );
};

const changedSinceSave = (saved: Record<string, string>, draft: Record<string, string>) =>
  Object.keys({ ...saved, ...draft }).filter(k => draft[k] !== saved[k]);

// eslint-disable-next-line react-refresh/only-export-components
export const useDraft = () => {
  const value = useContext(DraftContext);
  if (!value) throw new Error('useDraft needs a DraftProvider.');
  return value;
};
