import { useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import Box from '@mui/material/Box';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import ChevronRightIcon from '@mui/icons-material/ChevronRight';
import UnfoldLessIcon from '@mui/icons-material/UnfoldLess';
import { WayMenu, WayMenuItem } from '@kododo-dev/way-shell';
import { useSections } from '../../context/SectionsContext';
import { useFlags } from '../../context/FlagsContext';
import { useDraft } from '../../context/DraftContext';
import { useI18n } from '../../i18n/I18nContext';
import { buildTree, findPath, type TreeNode } from '../../utils/tree';
import { matches, sectionMatches } from '../../utils/search';

/** The page of a section, e.g. section/Mail%3ASmtp for Mail:Smtp. */
// eslint-disable-next-line react-refresh/only-export-components
export const sectionPath = (key: string) => `section/${encodeURIComponent(key)}`;

// ConfigWay's items in the shell's side menu, with the sections as a tree. Paths are relative to the Way's root: in
// the panel it is under #/config/, on its own page under #/.
const SideMenu = () => {
  const { sections } = useSections();
  const { available: flagsAvailable } = useFlags();
  const { draft, changedKeys, search } = useDraft();
  const { t } = useI18n();
  const path = useParams()['*'] ?? '';
  const isFlags = path === 'flags' || path.startsWith('flags/') || path.startsWith('flag/');
  const current = path.startsWith('section/') ? path.slice('section/'.length) : '';

  const tree = useMemo(() => buildTree(sections), [sections]);

  // Parts of the names (Mail in Mail:Smtp) start open, sections with groups closed; the way to the current page opens.
  const [open, setOpen] = useState<Set<string>>(() => initialOpen(tree, current));
  const [seen, setSeen] = useState({ tree, current });
  if (seen.tree !== tree || seen.current !== current) {
    setSeen({ tree, current });
    const add = seen.tree !== tree ? initialOpen(tree, current) : new Set(findPath(tree, current).slice(0, -1).map(n => n.path));
    if ([...add].some(p => !open.has(p))) setOpen(new Set([...open, ...add]));
  }

  const query = search.trim();
  const shown = useMemo(() => {
    if (!query) return tree;
    const filter = (nodes: TreeNode[]): TreeNode[] => nodes.flatMap(n => {
      const children = filter(n.children);
      const hit = matches(n.name, query) || n.sections.some(s => sectionMatches(s, s.key, draft, query));
      return hit || children.length > 0 ? [{ ...n, children }] : [];
    });
    return filter(tree);
  }, [tree, query, draft]);

  const toggle = (p: string) => setOpen(prev => {
    const next = new Set(prev);
    if (next.has(p)) next.delete(p); else next.add(p);
    return next;
  });

  const hasChanges = (p: string) => [...changedKeys].some(k => k.startsWith(p + ':'));

  const renderNodes = (nodes: TreeNode[], depth: number) => nodes.map(node => {
    const isOpen = !!query || open.has(node.path);
    const kids = node.children.length > 0;
    return (
      <Box key={node.path} component="li" sx={{ listStyle: 'none' }}>
        <Box sx={{ display: 'flex', alignItems: 'center', pl: depth * 2, '--way-menu-indent': '4px' }}>
          {kids ? (
            <IconButton
              size="small"
              aria-label={`${isOpen ? t.collapse : t.expand}: ${node.name}`}
              aria-expanded={isOpen}
              disabled={!!query}
              onClick={() => toggle(node.path)}
              sx={{ width: 28, height: 28, flexShrink: 0 }}
            >
              <ChevronRightIcon fontSize="small" sx={{ transition: 'transform .15s', transform: isOpen ? 'rotate(90deg)' : undefined }} />
            </IconButton>
          ) : <Box sx={{ width: 28, flexShrink: 0 }} />}
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <WayMenuItem
              path={sectionPath(node.path)}
              label={node.name}
              selected={current === node.path}
              end={hasChanges(node.path) ? <ChangeDot label={t.unsavedChanges} /> : undefined}
            />
          </Box>
        </Box>
        {kids && isOpen && <Box component="ul" sx={{ m: 0, p: 0 }}>{renderNodes(node.children, depth + 1)}</Box>}
      </Box>
    );
  });

  return (
    <WayMenu>
      {flagsAvailable && <WayMenuItem path="flags" label={t.featureFlags} selected={isFlags} />}
      <WayMenuItem path="" label={t.allSettings} selected={path === '' || path === 'all'} />
      {tree.length > 0 && (
        <Box component="nav" aria-labelledby="configway-sections" sx={{ mt: 1.5 }}>
          <Box sx={{ display: 'flex', alignItems: 'center', pl: 'var(--way-menu-indent, 12px)', minHeight: 32 }}>
            <Typography id="configway-sections" color="textSecondary" sx={{ flex: 1, fontSize: '0.75rem', fontWeight: 600, letterSpacing: '0.04em', textTransform: 'uppercase' }}>
              {t.sections}
            </Typography>
            {open.size > 0 && !query && (
              <Tooltip title={t.collapseAll}>
                <IconButton size="small" aria-label={t.collapseAll} onClick={() => setOpen(new Set())}><UnfoldLessIcon fontSize="small" /></IconButton>
              </Tooltip>
            )}
          </Box>
          {/* The text of the tree lines up with the items above it: the arrow sits in the indent. */}
          <Box component="ul" sx={{ m: 0, p: 0, pl: 'max(0px, calc(var(--way-menu-indent, 12px) - 32px))' }}>{renderNodes(shown, 0)}</Box>
        </Box>
      )}
    </WayMenu>
  );
};

const ChangeDot = ({ label }: { label: string }) => (
  <Box component="span" role="img" aria-label={label} title={label} sx={{ width: 8, height: 8, ml: 1, borderRadius: '50%', bgcolor: 'primary.main', flexShrink: 0 }} />
);

function initialOpen(tree: TreeNode[], current: string): Set<string> {
  const open = new Set(findPath(tree, current).slice(0, -1).map(n => n.path));
  const walk = (nodes: TreeNode[]) => nodes.forEach(n => {
    // A part of the names has no fields of its own: its node is only a way to the sections.
    if (n.children.length > 0 && !n.sections.some(s => s.key === n.path)) open.add(n.path);
    walk(n.children);
  });
  walk(tree);
  return open;
}

export default SideMenu;
