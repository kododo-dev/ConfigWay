import { useState } from 'react';
import type { ReactNode } from 'react';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import RestoreIcon from '@mui/icons-material/Restore';
import { useI18n } from '../../i18n/I18nContext';
import Highlight from '../common/Highlight';

interface GroupProps {
  title: string;
  /** Read instead of the title by the buttons, e.g. with the number of the item. */
  description?: string | null;
  count?: number;
  /** 0 is a card; the others are parts of it. */
  depth: number;
  searchQuery: string;
  resetLabel?: string;
  onReset?: () => void;
  children: ReactNode;
}

/** A part of the settings that can be folded. */
const Group = ({ title, description, count, depth, searchQuery, resetLabel, onReset, children }: GroupProps) => {
  const { t } = useI18n();
  const [folded, setFolded] = useState(false);
  const open = !folded || !!searchQuery;

  return (
    <Box
      component="section"
      sx={depth === 0
        ? { border: 1, borderColor: 'divider', borderRadius: '10px', bgcolor: 'background.paper', overflow: 'hidden' }
        : { borderTop: 1, borderColor: 'divider' }}
    >
      <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1, pl: indent(depth), pr: 1.5, py: 1, minHeight: 52 }}>
        <Box sx={{ flex: '1 1 180px', minWidth: 0 }}>
          <Typography component={depth === 0 ? 'h2' : 'h3'} sx={{ fontSize: depth === 0 ? '1rem' : '0.9rem', fontWeight: 600, overflowWrap: 'anywhere' }}>
            <Highlight text={title} query={searchQuery} />
            {count !== undefined && <Typography component="span" color="textSecondary" sx={{ ml: 1, fontSize: '0.875rem' }}>{count}</Typography>}
          </Typography>
          {description && <Typography color="textSecondary" sx={{ fontSize: '0.8125rem' }}>{description}</Typography>}
        </Box>
        {onReset && !searchQuery && (depth === 0
          ? <Button size="small" color="inherit" startIcon={<RestoreIcon />} onClick={onReset}>{resetLabel}</Button>
          : (
            <Tooltip title={resetLabel}>
              <IconButton aria-label={`${resetLabel}: ${title}`} onClick={onReset}><RestoreIcon fontSize="small" /></IconButton>
            </Tooltip>
          ))}
        {!searchQuery && (
          <IconButton aria-label={`${open ? t.collapse : t.expand}: ${title}`} aria-expanded={open} onClick={() => setFolded(open)}>
            <ExpandMoreIcon fontSize="small" sx={{ transform: open ? 'rotate(180deg)' : undefined }} />
          </IconButton>
        )}
      </Box>
      {open && children}
    </Box>
  );
};

/** The space before what is at this depth. */
// eslint-disable-next-line react-refresh/only-export-components
export const indent = (depth: number) => ({ xs: 2 + Math.min(depth, 3), md: 2.5 + depth * 2 });

export default Group;
