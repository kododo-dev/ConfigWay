import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { useShell } from '@kododo-dev/way-shell';
import { fetchConfiguration } from '../api/api';
import type { Section } from '../api/api.model';

interface SectionsContextValue {
  sections: Section[];
  loading: boolean;
  error: string | null;
  /** Resolves to false when the settings could not be loaded. */
  reload: () => Promise<boolean>;
}

const SectionsContext = createContext<SectionsContextValue>({
  sections: [],
  loading: false,
  error: null,
  reload: async () => false,
});

export const SectionsProvider = ({ children }: { children: React.ReactNode }) => {
  const { api } = useShell();
  const [sections, setSections] = useState<Section[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async () => {
    try {
      setLoading(true);
      setError(null);
      setSections(await fetchConfiguration(api));
      return true;
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to load');
      return false;
    } finally {
      setLoading(false);
    }
  }, [api]);

  // eslint-disable-next-line react-hooks/set-state-in-effect
  useEffect(() => { reload(); }, [reload]);

  return (
    <SectionsContext.Provider value={{ sections, loading, error, reload }}>
      {children}
    </SectionsContext.Provider>
  );
};

// eslint-disable-next-line react-refresh/only-export-components
export const useSections = () => useContext(SectionsContext);
