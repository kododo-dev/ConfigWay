import { useState } from 'react';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Link from '@mui/material/Link';
import Snackbar from '@mui/material/Snackbar';
import Switch from '@mui/material/Switch';
import Typography from '@mui/material/Typography';
import AddIcon from '@mui/icons-material/Add';
import { EmptyState, ListHead, LoadingRows, SearchField, Section, StatusTag, columnsSx, listSx, pageSx, useShell } from '@kododo-dev/way-shell';
import { ApiError } from '../api/api';
import { resetFlag, saveFlag } from '../api/flags';
import type { FeatureFlag, FeatureFlagItem } from '../api/flags';
import Errors from '../components/common/Errors';
import LoadError from '../components/common/LoadError';
import PageHeader from '../components/layout/PageHeader';
import Highlight from '../components/common/Highlight';
import { flagSummary } from '../components/flags/flagSummary';
import { useFlags } from '../context/FlagsContext';
import { useI18n } from '../i18n/I18nContext';

interface Toggled {
  previous: FeatureFlag;
  /** Without an override before the switch, undo removes the override instead of saving one. */
  hadOverride: boolean;
  message: string;
}

/** The list of feature flags, with a switch to turn each on or off at once. */
const FlagsPage = () => {
  const { data, loading, error, reload } = useFlags();
  const { api, navigate, href, wayId } = useShell();
  const { t, lang } = useI18n();

  const [search, setSearch] = useState('');
  const [pending, setPending] = useState<string | null>(null);
  const [toggled, setToggled] = useState<Toggled | null>(null);
  const [toggleError, setToggleError] = useState<string | null>(null);

  const run = async (id: string, action: () => Promise<void>) => {
    setPending(id);
    setToggleError(null);
    try {
      await action();
      await reload();
      return true;
    } catch (e) {
      setToggleError(e instanceof ApiError ? e.messages.join(' ') : e instanceof Error ? e.message : t.unexpectedError);
      return false;
    } finally {
      setPending(null);
    }
  };

  const toggle = async (item: FeatureFlagItem) => {
    const next = { ...item.flag, enabled: !item.flag.enabled };
    if (await run(item.id, () => saveFlag(api, next)))
      setToggled({
        previous: item.flag,
        hadOverride: item.hasOverride,
        message: next.enabled ? t.flagTurnedOn(item.id) : t.flagTurnedOff(item.id),
      });
  };

  const undo = async () => {
    if (!toggled) return;
    const { previous, hadOverride } = toggled;
    setToggled(null);
    await run(previous.id, () => (hadOverride ? saveFlag(api, previous) : resetFlag(api, previous.id)));
  };

  const q = search.trim().toLowerCase();
  const items = (data?.flags ?? []).filter(i =>
    !q || i.id.toLowerCase().includes(q) || (i.flag.description ?? '').toLowerCase().includes(q));

  const names = [t.columnOn, t.columnFlag, t.columnWhen, t.columnState];

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', height: '100%', overflow: 'hidden' }}>
      <PageHeader
        title={t.featureFlags}
        onRefresh={() => void reload()}
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => navigate(wayId, 'flags/new')}>{t.newFlag}</Button>}
      />

      <Box sx={{ ...pageSx, display: 'flex', flexDirection: 'column', gap: 2, '& > *': { flexShrink: 0 } }}>
        {error && <LoadError onRetry={() => void reload()} />}
        <Errors messages={toggleError ? [toggleError] : []} />
        {data && !data.isFeatureManagementRegistered && <Alert severity="warning">{t.featureManagementMissing}</Alert>}
        {data && data.flags.length > 0 && <SearchField value={search} onChange={setSearch} label={t.flagsSearchPlaceholder} />}

        {(data || loading) && (
          <Section flush>
            {!data ? <LoadingRows /> : data.flags.length === 0 ? (
              <EmptyState title={t.noFlags} text={t.noFlagsText} />
            ) : items.length === 0 ? (
              <EmptyState title={t.noResults} text={t.noResultsText} action={<Button variant="outlined" color="inherit" onClick={() => setSearch('')}>{t.clearSearch}</Button>} />
            ) : (
              <Box sx={listSx}>
                <ListHead columns={COLUMNS} names={names} />
                {items.map(item => {
                  const path = `flag/${encodeURIComponent(item.id)}`;
                  return (
                    <Box key={item.id} data-testid={`flag-row-${item.id}`} sx={{ ...columnsSx(COLUMNS), position: 'relative', overflowWrap: 'anywhere', '&:hover': { bgcolor: 'action.hover' } }}>
                      <Box sx={{ position: 'relative', zIndex: 1, ml: -1, width: 'fit-content' }}>
                        <Switch
                          checked={item.flag.enabled}
                          disabled={pending !== null || item.error !== null}
                          onChange={() => void toggle(item)}
                          slotProps={{ input: { 'aria-label': item.id } }}
                        />
                      </Box>
                      <Box sx={{ minWidth: 0 }}>
                        <Link
                          href={href(wayId, path) ?? undefined}
                          underline="none"
                          color="inherit"
                          onClick={e => {
                            if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
                            e.preventDefault();
                            navigate(wayId, path);
                          }}
                          sx={{ fontSize: '0.9rem', fontWeight: 500, '&::after': { content: '""', position: 'absolute', inset: 0 }, '&:focus-visible::after': { outline: '2px solid', outlineColor: 'primary.main', outlineOffset: '-2px' } }}
                        >
                          <Highlight text={item.id} query={search.trim()} />
                        </Link>
                        {item.flag.description && <Typography color="textSecondary" sx={{ fontSize: '0.8125rem' }}><Highlight text={item.flag.description} query={search.trim()} /></Typography>}
                      </Box>
                      <Typography sx={{ fontSize: '0.875rem', color: item.flag.enabled ? undefined : 'text.secondary' }}>{flagSummary(item.flag, t, lang)}</Typography>
                      <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 0.5 }}>
                        {item.error && <StatusTag level="error">{t.badgeError}</StatusTag>}
                        {item.hasOverride && item.configured && <StatusTag>{t.badgeOverride}</StatusTag>}
                        {!item.configured && <StatusTag>{t.badgeConfigWayOnly}</StatusTag>}
                        {item.isDotnetSchema && <StatusTag>{t.badgeDotnetSchema}</StatusTag>}
                        {item.hasVariants && <StatusTag>{t.badgeVariants}</StatusTag>}
                      </Box>
                    </Box>
                  );
                })}
              </Box>
            )}
          </Section>
        )}
      </Box>

      <Snackbar
        open={toggled !== null}
        autoHideDuration={6000}
        onClose={(_, reason) => { if (reason !== 'clickaway') setToggled(null); }}
        message={toggled?.message}
        action={<Button size="small" color="inherit" onClick={() => void undo()}>{t.undo}</Button>}
      />
    </Box>
  );
};

const COLUMNS = '56px minmax(0, 1.3fr) minmax(0, 1fr) 200px';

export default FlagsPage;
