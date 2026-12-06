import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import AddIcon from '@mui/icons-material/Add';
import DeleteOutlineIcon from '@mui/icons-material/DeleteOutlined';
import RestoreIcon from '@mui/icons-material/Restore';
import { useI18n } from '../../i18n/I18nContext';
import FieldEditor from './FieldEditor';
import Group, { indent } from './Group';
import SectionCard from './SectionCard';
import type { SettingsHandlers } from './SectionCard';
import type { ArrayField, ArrayItem, Field } from '../../api/api.model';
import {
  itemFullKey, itemFieldFullKey,
  buildNewItemDraft, collectItemKeys, nextArrayIndex,
  buildArrayResetPatch, arrayHasOverrides,
  buildFieldResetPatch, complexItemHasOverrides, buildComplexItemResetPatch,
} from '../../utils/settings';

interface ArrayCardProps extends SettingsHandlers {
  array: ArrayField;
  /** The full key of the array. */
  arrayPrefix: string;
  depth: number;
}

const ArrayCard = ({ array, arrayPrefix, depth, ...handlers }: ArrayCardProps) => {
  const { t } = useI18n();
  const { draft, onChange, onAdd, onRemove, onReset, searchQuery = '' } = handlers;

  // A deletable item stays shown while its keys are in the draft.
  const serverItemIndices = array.items
    .filter(item => {
      if (!item.isDeletable) return true;
      if (array.isSimple) return itemFullKey(arrayPrefix, item.index) in draft;
      return collectItemKeys(array, arrayPrefix, item.index).some(k => k in draft);
    })
    .map(i => i.index);

  // Items added in the draft and not saved yet.
  const serverIndexSet = new Set(array.items.map(i => i.index));
  const draftOnlyIndices = Object.keys(draft)
    .filter(k => k.startsWith(arrayPrefix + ':'))
    .map(k => parseInt(k.slice(arrayPrefix.length + 1).split(':')[0], 10))
    .filter(n => !isNaN(n) && !serverIndexSet.has(n));

  const allIndices: number[] = [...new Set([...serverItemIndices, ...draftOnlyIndices])].sort((a, b) => a - b);

  const handleAdd = () => {
    // Past the removed items too, so that a new item never takes the place of one that is being deleted.
    const newIndex = nextArrayIndex({ ...array, items: [...array.items, ...allIndices.map(i => ({ index: i } as ArrayItem))] });
    onAdd(buildNewItemDraft(array, arrayPrefix, newIndex));
  };

  const handleRemove = (index: number) => {
    const originalItem = array.items.find(i => i.index === index);
    const draftPrefix = itemFullKey(arrayPrefix, index) + ':';
    const simpleKey = itemFullKey(arrayPrefix, index);
    onRemove(originalItem ? collectItemKeys(array, arrayPrefix, index) : []);
    Object.keys(draft)
      .filter(k => k === simpleKey || k.startsWith(draftPrefix))
      .forEach(k => onChange(k, '__DELETE__'));
  };

  return (
    <Group
      title={array.name}
      description={array.description}
      count={allIndices.length}
      depth={depth}
      searchQuery={searchQuery}
      resetLabel={t.resetArray}
      onReset={onReset && arrayHasOverrides(array, arrayPrefix, draft) ? () => onReset(buildArrayResetPatch(array, arrayPrefix, draft)) : undefined}
    >
      {allIndices.map((index, position) => {
        const serverItem = array.items.find(i => i.index === index);
        const isDeletable = serverItem ? serverItem.isDeletable : true;
        const item = serverItem ?? array.template;
        const label = `${array.name} ${position + 1}`;
        const remove = isDeletable && (
          <Tooltip title={t.removeItem}>
            <IconButton aria-label={`${t.removeItem}: ${label}`} onClick={() => handleRemove(index)}><DeleteOutlineIcon fontSize="small" /></IconButton>
          </Tooltip>
        );

        if (array.isSimple) {
          // A secret is edited as text whatever its type, so that it stays masked.
          const field: Field = {
            key: String(index), name: label, type: item.isSensitive ? 'String' : (item.type ?? 'String') as Field['type'],
            value: serverItem ? item.value : null, defaultValue: item.defaultValue,
            isSensitive: item.isSensitive, hasOverride: serverItem ? item.hasOverride : false, description: null, options: item.options ?? null,
          };
          const fullKey = itemFullKey(arrayPrefix, index);
          return (
            <Box key={index} sx={{ display: 'flex', alignItems: 'flex-start', '& > :first-of-type': { flex: 1, minWidth: 0 } }}>
              <FieldEditor
                field={field}
                fullKey={fullKey}
                draft={draft[fullKey] ?? ''}
                onChange={onChange}
                onReset={!isDeletable && onReset ? () => onReset(buildFieldResetPatch(fullKey, field)) : undefined}
                depth={depth}
                searchQuery={searchQuery}
              />
              {remove && <Box sx={{ alignSelf: 'stretch', borderTop: 1, borderColor: 'divider', pt: 1.25, pr: 1.5 }}>{remove}</Box>}
            </Box>
          );
        }

        // In an item the user added there are no defaults to go back to.
        const inItem = { ...handlers, onReset: isDeletable ? undefined : onReset };
        const itemPrefix = itemFullKey(arrayPrefix, index);
        return (
          <Box key={index} role="group" aria-label={label}>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1, pl: indent(depth), pr: 1.5, minHeight: 48, borderTop: 1, borderColor: 'divider' }}>
              <Typography sx={{ flex: 1, fontSize: '0.875rem', fontWeight: 600 }}>{label}</Typography>
              {!isDeletable && onReset && complexItemHasOverrides(array, arrayPrefix, index, draft) && (
                <Tooltip title={t.resetItem}>
                  <IconButton aria-label={`${t.resetItem}: ${label}`} onClick={() => onReset(buildComplexItemResetPatch(array, arrayPrefix, index, draft))}><RestoreIcon fontSize="small" /></IconButton>
                </Tooltip>
              )}
              {remove}
            </Box>
            {item.fields.map(f => {
              const fk = itemFieldFullKey(arrayPrefix, index, f.key);
              return (
                <FieldEditor
                  key={f.key}
                  field={serverItem ? f : { ...f, value: null }}
                  fullKey={fk}
                  draft={draft[fk] ?? ''}
                  onChange={onChange}
                  onReset={inItem.onReset && (() => inItem.onReset!(buildFieldResetPatch(fk, f)))}
                  depth={depth + 1}
                  searchQuery={searchQuery}
                />
              );
            })}
            {item.sections.map(sub => <SectionCard key={sub.key} section={sub} prefix={`${itemPrefix}:${sub.key}`} depth={depth + 1} {...inItem} searchQuery="" />)}
            {item.arrays.map(nested => <ArrayCard key={nested.key} array={nested} arrayPrefix={`${itemPrefix}:${nested.key}`} depth={depth + 1} {...inItem} searchQuery="" />)}
          </Box>
        );
      })}

      <Box sx={{ pl: indent(depth), py: 1.25, borderTop: 1, borderColor: 'divider' }}>
        <Button variant="outlined" color="inherit" startIcon={<AddIcon />} aria-label={`${t.addItem}: ${array.name}`} onClick={handleAdd}>{t.addItem}</Button>
      </Box>
    </Group>
  );
};

export default ArrayCard;
