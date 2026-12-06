import type { ReactNode } from 'react';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import RefreshIcon from '@mui/icons-material/Refresh';
import { PageHeader as ShellPageHeader } from '@kododo-dev/way-shell';
import { useI18n } from '../../i18n/I18nContext';

interface PageHeaderProps {
  title: string;
  subtitle?: ReactNode;
  /** Loading again drops unsaved changes, so it is off while there are some. */
  onRefresh?: () => void;
  canSave?: boolean;
  saving?: boolean;
  onSave?: () => void;
  onDiscard?: () => void;
  /** More actions, after the others. */
  actions?: ReactNode;
}

const PageHeader = ({ title, subtitle, onRefresh, canSave, saving, onSave, onDiscard, actions }: PageHeaderProps) => {
  const { t } = useI18n();
  return (
    <ShellPageHeader title={title} subtitle={subtitle}>
      {onRefresh && (
        <Tooltip title={t.refreshTooltip}>
          <Box component="span" sx={{ display: { xs: 'none', md: 'block' } }}><IconButton aria-label={t.refreshTooltip} disabled={!!onDiscard || saving} onClick={onRefresh}><RefreshIcon /></IconButton></Box>
        </Tooltip>
      )}
      {onDiscard && <Button variant="outlined" color="inherit" disabled={saving} onClick={onDiscard}>{t.discard}</Button>}
      {onSave && <Button variant="contained" disabled={saving || !canSave} onClick={onSave}>{saving ? t.saving : t.save}</Button>}
      {actions}
    </ShellPageHeader>
  );
};

export default PageHeader;
