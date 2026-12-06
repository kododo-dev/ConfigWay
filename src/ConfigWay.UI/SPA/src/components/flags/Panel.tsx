import type { ReactNode } from 'react';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';

// eslint-disable-next-line react-refresh/only-export-components
export const HINT = { fontSize: '0.8125rem', color: 'text.secondary' } as const;

interface PanelProps {
  title: ReactNode;
  /** Actions on the right of the title. */
  actions?: ReactNode;
  children: ReactNode;
  /** Within another panel, e.g. a condition of the flag. */
  inner?: boolean;
  /** A red border, e.g. for a condition the API turned down. */
  invalid?: boolean;
}

/** A card of the flag editor. */
const Panel = ({ title, actions, children, inner, invalid }: PanelProps) => (
  <Box
    component="section"
    sx={{ border: 1, borderColor: invalid ? 'error.main' : 'divider', borderRadius: '10px', bgcolor: inner ? undefined : 'background.paper' }}
  >
    <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1, px: inner ? 2 : 2.5, py: 1, minHeight: 52, borderBottom: 1, borderColor: 'divider' }}>
      <Typography component={inner ? 'h3' : 'h2'} sx={{ fontSize: inner ? '0.9rem' : '1rem', fontWeight: 600, flex: 1, minWidth: 0 }}>{title}</Typography>
      {actions}
    </Box>
    <Box sx={{ p: inner ? 2 : 2.5, display: 'flex', flexDirection: 'column', gap: 2 }}>{children}</Box>
  </Box>
);

export default Panel;
