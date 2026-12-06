import { useId } from 'react';
import Box from '@mui/material/Box';
import IconButton from '@mui/material/IconButton';
import InputAdornment from '@mui/material/InputAdornment';
import MenuItem from '@mui/material/MenuItem';
import Switch from '@mui/material/Switch';
import TextField from '@mui/material/TextField';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import ClearIcon from '@mui/icons-material/Clear';
import RestoreIcon from '@mui/icons-material/Restore';
import UndoIcon from '@mui/icons-material/Undo';
import { StatusTag, codeSx } from '@kododo-dev/way-shell';
import type { EnumOption, Field } from '../../api/api.model';
import { SENSITIVE_RESET, SENSITIVE_PENDING_RESET } from '../../utils/settings';
import { useI18n } from '../../i18n/I18nContext';
import Highlight from '../common/Highlight';
import { indent } from './Group';

interface FieldEditorProps {
  field: Field;
  fullKey: string;
  draft: string;
  onChange: (key: string, value: string) => void;
  onReset?: () => void;
  depth?: number;
  searchQuery?: string;
}

const DOTS = '●●●●●●●●';

/** Configuration reads booleans in any case, e.g. "true" from an environment variable. */
const isTrue = (value: string) => value.trim().toLowerCase() === 'true';

/** The option a value stands for: its name in any case, or its number, as configuration reads enums. */
const findOption = (options: EnumOption[], value: string): EnumOption | undefined => {
  const text = value.trim();
  if (!text) return undefined;
  const lower = text.toLowerCase();
  return options.find(o => o.value.toLowerCase() === lower)
    ?? (/^[-+]?\d+$/.test(text) ? options.find(o => Number(o.number) === Number(text)) : undefined);
};

const FieldEditor = ({ field, fullKey, draft, onChange, onReset, depth = 0, searchQuery = '' }: FieldEditorProps) => {
  const { t } = useI18n();
  const id = useId();
  const original = field.isSensitive
    ? (field.value !== null || field.hasOverride) ? SENSITIVE_RESET : ''
    : field.value ?? '';
  const isChanged = draft !== original;

  const isOverridden = onReset != null && (
    field.isSensitive
      ? (
          draft === SENSITIVE_RESET
            ? field.hasOverride
            : draft !== SENSITIVE_PENDING_RESET && (draft !== '' || field.defaultValue !== null)
        )
      : draft !== (field.defaultValue ?? '')
  );

  const common = {
    id,
    fullWidth: true,
    size: 'small' as const,
    onChange: (e: { target: { value: string } }) => onChange(fullKey, e.target.value),
    sx: { maxWidth: 520, '& .MuiInputBase-input': codeSx },
  };

  // An empty draft leaves the value to the default, e.g. in an item that is not saved yet.
  const effective = draft !== '' ? draft : (field.defaultValue ?? '');

  const renderInput = () => {
    switch (field.type) {
      case 'Bool':
        return (
          <Box sx={{ display: 'flex', alignItems: 'center', flex: '1 1 200px', minHeight: 40 }}>
            <Switch
              id={id}
              checked={isTrue(effective)}
              // Switching back gives the saved text again, e.g. "true", so that it does not count as a change.
              onChange={e => onChange(fullKey, original !== '' && e.target.checked === isTrue(original) ? original : e.target.checked ? 'True' : 'False')}
            />
            <Typography sx={{ fontSize: '0.875rem' }}>{effective.trim() === '' ? t.notSet : isTrue(effective) ? t.boolOn : t.boolOff}</Typography>
          </Box>
        );

      case 'Number':
        // Configuration reads numbers with a dot only; a typed comma becomes one.
        return (
          <TextField
            {...common}
            value={draft}
            onChange={e => onChange(fullKey, e.target.value.replace(/,/g, '.'))}
            placeholder={field.defaultValue || t.notSet}
            slotProps={{ htmlInput: { inputMode: 'decimal' } }}
          />
        );

      case 'Enum': {
        const options = field.options ?? [];
        const selected = findOption(options, effective);
        // A value that matches no option is still shown, so that it can be seen and replaced.
        const unknown = !selected && draft.trim() !== '' ? draft : null;
        return (
          <TextField {...common} select value={selected?.value ?? unknown ?? ''} slotProps={{ select: { displayEmpty: true, SelectDisplayProps: { 'aria-labelledby': `${id}-name` } } }}>
            {unknown !== null && <MenuItem value={unknown} disabled>{unknown}</MenuItem>}
            {options.map(opt => <MenuItem key={opt.value} value={opt.value}>{opt.label}</MenuItem>)}
          </TextField>
        );
      }

      default:
        if (field.isSensitive) {
          const showClear = draft === SENSITIVE_RESET
            ? field.value !== null
            : (draft !== '' && draft !== SENSITIVE_PENDING_RESET);
          const hasValue =
            (draft === SENSITIVE_RESET && field.value !== null) ||
            (draft === SENSITIVE_PENDING_RESET && field.defaultValue !== null);
          return (
            <TextField
              {...common}
              type="password"
              value={(draft === SENSITIVE_RESET || draft === SENSITIVE_PENDING_RESET) ? '' : draft}
              placeholder={hasValue ? DOTS : t.notSet}
              slotProps={{
                htmlInput: { autoComplete: 'new-password' },
                input: {
                  endAdornment: showClear ? (
                    <InputAdornment position="end">
                      <Tooltip title={t.clearValue}>
                        <IconButton size="small" aria-label={`${t.clearValue}: ${field.name}`} onClick={() => onChange(fullKey, '')}>
                          <ClearIcon fontSize="small" />
                        </IconButton>
                      </Tooltip>
                    </InputAdornment>
                  ) : undefined,
                },
              }}
            />
          );
        }
        return <TextField {...common} multiline value={draft} placeholder={field.defaultValue || t.notSet} />;
    }
  };

  const before = field.isSensitive || !original ? null
    : field.type === 'Bool' ? (isTrue(original) ? t.boolOn : t.boolOff)
    : field.type === 'Enum' ? (findOption(field.options ?? [], original)?.label ?? original)
    : original;

  return (
    <Box
      sx={{
        display: 'grid', gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'minmax(160px, 250px) minmax(0, 1fr)' }, columnGap: 2.5, rowGap: 0.75,
        alignItems: 'start', pl: indent(depth), pr: 2, py: 1.25, borderTop: 1, borderColor: 'divider',
      }}
    >
      <Box component="label" id={`${id}-name`} htmlFor={id} sx={{ minWidth: 0, pt: { md: 0.25 }, overflowWrap: 'anywhere' }}>
        <Typography component="span" sx={{ display: 'block', fontSize: '0.875rem', fontWeight: 500 }}>
          <Highlight text={field.name || `[${field.key}]`} query={searchQuery} />
        </Typography>
        <Typography component="span" color="textSecondary" sx={{ ...codeSx, display: 'block', fontSize: '0.75rem' }}>{fullKey}</Typography>
        {field.description && <Typography component="span" color="textSecondary" sx={{ display: 'block', mt: 0.25, fontSize: '0.8125rem' }}>{field.description}</Typography>}
      </Box>

      <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1 }}>
        <Box sx={{ display: 'flex', flex: '1 1 220px', minWidth: 0 }}>{renderInput()}</Box>
        {isChanged && (
          <>
            <StatusTag><Box component="span" title={before ?? undefined} sx={{ maxWidth: 200, overflow: 'hidden', textOverflow: 'ellipsis' }}>{before ? t.changedFrom(before) : t.changed}</Box></StatusTag>
            <Tooltip title={t.undoChange}>
              <IconButton aria-label={`${t.undoChange}: ${field.name || fullKey}`} onClick={() => onChange(fullKey, original)}><UndoIcon fontSize="small" /></IconButton>
            </Tooltip>
          </>
        )}
        {isOverridden && (
          <Tooltip title={t.resetField}>
            <IconButton aria-label={`${t.resetField}: ${field.name || fullKey}`} onClick={onReset}><RestoreIcon fontSize="small" /></IconButton>
          </Tooltip>
        )}
      </Box>
    </Box>
  );
};

export default FieldEditor;
