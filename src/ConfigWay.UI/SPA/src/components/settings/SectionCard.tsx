import FieldEditor from './FieldEditor';
import ArrayCard from './ArrayCard';
import Group from './Group';
import type { Section } from '../../api/api.model';
import { useI18n } from '../../i18n/I18nContext';
import { fieldFullKey, buildFieldResetPatch, buildSectionResetPatch, sectionHasOverrides } from '../../utils/settings';
import type { ResetPatch } from '../../utils/settings';
import { arrayMatches, fieldMatches, matches, sectionMatches } from '../../utils/search';

export interface SettingsHandlers {
  draft: Record<string, string>;
  onChange: (key: string, value: string) => void;
  onAdd: (patch: Record<string, string>) => void;
  onRemove: (keysToDelete: string[]) => void;
  /** Without it there are no defaults to go back to, e.g. in an item the user added. */
  onReset?: (patch: ResetPatch) => void;
  searchQuery?: string;
}

interface SectionCardProps extends SettingsHandlers {
  section: Section;
  /** The full key of the section. */
  prefix: string;
  depth?: number;
}

const SectionCard = ({ section, prefix, depth = 0, ...handlers }: SectionCardProps) => {
  const { t } = useI18n();
  const { draft, onChange, onReset, searchQuery = '' } = handlers;
  const all = !searchQuery || matches(section.name, searchQuery) || matches(section.key, searchQuery);

  const fields = all ? section.fields : section.fields.filter(f => fieldMatches(f, fieldFullKey(prefix, f.key), draft, searchQuery));
  const sections = all ? section.sections : section.sections.filter(s => sectionMatches(s, fieldFullKey(prefix, s.key), draft, searchQuery));
  const arrays = all ? section.arrays : section.arrays.filter(a => arrayMatches(a, fieldFullKey(prefix, a.key), draft, searchQuery));

  if (!all && fields.length + sections.length + arrays.length === 0) return null;

  return (
    <Group
      title={section.name}
      description={section.description}
      depth={depth}
      searchQuery={searchQuery}
      resetLabel={t.resetSection}
      onReset={onReset && sectionHasOverrides(section, prefix, draft) ? () => onReset(buildSectionResetPatch(section, prefix, draft)) : undefined}
    >
      {fields.map(field => {
        const fk = fieldFullKey(prefix, field.key);
        return (
          <FieldEditor
            key={field.key}
            field={field}
            fullKey={fk}
            draft={draft[fk] ?? ''}
            onChange={onChange}
            onReset={onReset && (() => onReset(buildFieldResetPatch(fk, field)))}
            depth={depth}
            searchQuery={searchQuery}
          />
        );
      })}
      {sections.map(sub => <SectionCard key={sub.key} section={sub} prefix={fieldFullKey(prefix, sub.key)} depth={depth + 1} {...handlers} searchQuery={all ? '' : searchQuery} />)}
      {arrays.map(arr => <ArrayCard key={arr.key} array={arr} arrayPrefix={fieldFullKey(prefix, arr.key)} depth={depth + 1} {...handlers} searchQuery={all ? '' : searchQuery} />)}
    </Group>
  );
};

export default SectionCard;
