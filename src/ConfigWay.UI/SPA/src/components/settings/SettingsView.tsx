import { Fragment } from 'react';
import type { MouseEvent } from 'react';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Link from '@mui/material/Link';
import Typography from '@mui/material/Typography';
import { EmptyState, LoadingRows, SearchField, Section as Card, pageSx, useShell } from '@kododo-dev/way-shell';
import type { Section } from '../../api/api.model';
import { useSections } from '../../context/SectionsContext';
import { useDraft } from '../../context/DraftContext';
import { useI18n } from '../../i18n/I18nContext';
import { sectionMatches } from '../../utils/search';
import { namespaceOf } from '../../utils/tree';
import Errors from '../common/Errors';
import LoadError from '../common/LoadError';
import PageHeader from '../layout/PageHeader';
import { sectionPath } from '../layout/SideMenu';
import SectionCard from './SectionCard';

interface SettingsViewProps {
  title: string;
  /** The pages above this one, e.g. Mail for Mail:Smtp. */
  trail?: { name: string; path: string }[];
  /** With their full keys. */
  sections: Section[];
  /** A heading over the sections with the same part of the name (Mail in Mail:Smtp). */
  groupByNamespace?: boolean;
}

/** The sections with their settings. The edits are kept for all the pages and saved together. */
const SettingsView = ({ title, trail = [], sections, groupByNamespace }: SettingsViewProps) => {
  const { sections: loaded, loading, error, reload } = useSections();
  const { draft, changedKeys, saving, saveErrors, search, setSearch, change, patch, remove, reset, discard, save } = useDraft();
  const { t } = useI18n();
  const { navigate, href, wayId } = useShell();

  const changes = changedKeys.size;
  const query = search.trim();
  const shown = sections.filter(s => !query || sectionMatches(s, s.key, draft, query));

  const subtitle = trail.length === 0 ? undefined : trail.map((step, i) => (
    <Fragment key={step.path}>
      {i > 0 && ' / '}
      <Link
        href={href(wayId, sectionPath(step.path)) ?? undefined}
        onClick={(e: MouseEvent) => { if (e.button === 0 && !e.metaKey && !e.ctrlKey) { e.preventDefault(); navigate(wayId, sectionPath(step.path)); } }}
      >
        {step.name}
      </Link>
    </Fragment>
  ));

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%', overflow: 'hidden' }}>
      <PageHeader title={title} subtitle={subtitle} onRefresh={changes > 0 ? undefined : () => void reload()} />
      {/* What is typed during a save would be replaced by the values loaded after it. */}
      <Box inert={saving} aria-busy={saving} sx={{ ...pageSx, display: 'flex', flexDirection: 'column', gap: 2, '& > *': { flexShrink: 0 } }}>
        <Errors messages={saveErrors} />
        {error && <LoadError onRetry={() => void reload()} />}
        {loading && loaded.length === 0 && <Card flush><LoadingRows /></Card>}
        {!loading && !error && loaded.length === 0 && <Card flush><EmptyState title={t.noSectionsMessage} text={t.noSectionsText} /></Card>}
        {sections.length > 0 && <SearchField value={search} onChange={setSearch} label={t.searchPlaceholder} />}
        {sections.length > 0 && shown.length === 0 && (
          <Card flush>
            <EmptyState title={t.noResults} text={t.noResultsText} action={<Button variant="outlined" color="inherit" onClick={() => setSearch('')}>{t.clearSearch}</Button>} />
          </Card>
        )}
        {shown.map((section, i) => {
          const ns = namespaceOf(section.key);
          const heading = groupByNamespace && ns && ns !== namespaceOf(shown[i - 1]?.key ?? '');
          return (
            <Fragment key={keyOf(shown, i)}>
              {heading && (
                <Typography component="h2" sx={{ mt: i > 0 ? 1 : 0, mb: -1, fontSize: '0.875rem', fontWeight: 600 }}>
                  {ns.split(':').join(' / ')}
                </Typography>
              )}
              <SectionCard
                section={section}
                prefix={section.key}
                draft={draft}
                onChange={change}
                onAdd={patch}
                onRemove={remove}
                onReset={reset}
                searchQuery={query}
              />
            </Fragment>
          );
        })}
      </Box>
      {changes > 0 && (
        <Box
          role="region"
          aria-label={t.unsavedChanges}
          sx={{
            display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1, flexShrink: 0,
            mx: { xs: 2, md: 3.5 }, mb: { xs: 2, md: 2.5 }, px: 2, py: 1,
            border: 1, borderColor: 'divider', borderRadius: '10px', bgcolor: 'background.paper', boxShadow: '0 4px 16px rgba(0,0,0,0.08)',
          }}
        >
          <Box component="span" aria-hidden sx={{ width: 8, height: 8, borderRadius: '50%', bgcolor: 'primary.main' }} />
          <Typography sx={{ flex: { xs: '1 1 80%', sm: '1 1 160px' }, fontSize: '0.875rem', fontWeight: 500 }}>
            {`${t.unsavedChanges}: ${changes}`}
          </Typography>
          <Button variant="outlined" color="inherit" disabled={saving} onClick={discard}>{t.discard}</Button>
          <Button variant="contained" disabled={saving} onClick={() => void save()}>{saving ? t.saving : t.save}</Button>
        </Box>
      )}
    </Box>
  );
};

/** A group and a section with the same key (Smtp in Mail and the section Mail:Smtp) can be on one page. */
const keyOf = (sections: Section[], index: number) => {
  const key = sections[index].key;
  const before = sections.slice(0, index).filter(s => s.key === key).length;
  return before === 0 ? key : `${key}#${before}`;
};

export default SettingsView;
