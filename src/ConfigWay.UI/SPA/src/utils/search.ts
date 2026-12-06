import type { ArrayField, Field, Section } from '../api/api.model';
import { fieldFullKey } from './settings';

type Draft = Record<string, string>;

export const matches = (text: string, q: string) => text.toLowerCase().includes(q.toLowerCase());

/** A value that is a secret, or what stands for it, is not searched. */
export const fieldMatches = (field: Field, fullKey: string, draft: Draft, q: string) =>
  matches(field.name, q) || matches(field.key, q) ||
  (!field.isSensitive && (matches(draft[fullKey] ?? '', q) || matches(field.value ?? '', q)));

export function arrayMatches(array: ArrayField, prefix: string, draft: Draft, q: string): boolean {
  return matches(array.name, q) || matches(array.key, q) ||
    (array.isSimple
      ? Object.entries(draft).some(([key, value]) => key.startsWith(prefix + ':') && matches(value, q))
      : [...array.items, array.template].some(item => item.fields.some(f => fieldMatches(f, `${prefix}:${item.index}:${f.key}`, draft, q))));
}

export function sectionMatches(section: Section, prefix: string, draft: Draft, q: string): boolean {
  if (matches(section.name, q) || matches(section.key, q)) return true;
  return section.fields.some(f => fieldMatches(f, fieldFullKey(prefix, f.key), draft, q)) ||
    section.sections.some(s => sectionMatches(s, fieldFullKey(prefix, s.key), draft, q)) ||
    section.arrays.some(a => arrayMatches(a, fieldFullKey(prefix, a.key), draft, q));
}
