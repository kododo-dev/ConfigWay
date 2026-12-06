import type { Section } from '../api/api.model';

/** A place in the menu: a part of a section's name (Mail in Mail:Smtp), a section or a group inside one. */
export interface TreeNode {
  /** The full key, e.g. Mail, Mail:Smtp or Mail:Smtp:Credentials. */
  path: string;
  name: string;
  /** What the node's page shows, with full keys; a part of the names shows all the sections under it. */
  sections: Section[];
  children: TreeNode[];
}

const lastPart = (key: string) => key.slice(key.lastIndexOf(':') + 1);

/** A group inside a section as a section of its own, with its full key. */
const asSection = (section: Section, path: string): Section => ({ ...section, key: path });

/** Configuration keys do not depend on the case of the letters. */
const samePath = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();
const isUnder = (key: string, path: string) => key.toLowerCase().startsWith(path.toLowerCase() + ':');

/**
 * The sections as a tree: a section named Mail:Smtp is Smtp under Mail, and the groups of fields in a section
 * (e.g. Credentials) are under the section. The order is the order of the sections. A group and a section with the
 * same key (Smtp in Mail and the section Mail:Smtp) are one node that shows both.
 */
export function buildTree(sections: Section[]): TreeNode[] {
  const roots: TreeNode[] = [];
  const byPath = new Map<string, TreeNode>();

  const nodeAt = (path: string): TreeNode => {
    let node = byPath.get(path.toLowerCase());
    if (node) return node;
    const cut = path.lastIndexOf(':');
    node = { path, name: lastPart(path), sections: [], children: [] };
    byPath.set(path.toLowerCase(), node);
    (cut < 0 ? roots : nodeAt(path.slice(0, cut)).children).push(node);
    return node;
  };

  const addGroups = (section: Section, prefix: string) => {
    for (const sub of section.sections) {
      const path = `${prefix}:${sub.key}`;
      const node = nodeAt(path);
      if (node.sections.length === 0 && sub.name) node.name = sub.name;
      node.sections.push(asSection(sub, path));
      addGroups(sub, path);
    }
  };

  for (const section of sections) {
    const node = nodeAt(section.key);
    // Without [Display] the server sends the key as the name.
    if (section.name && section.name !== section.key) node.name = section.name;
    node.sections.push(section);
    addGroups(section, section.key);
  }

  // A part of the names shows every section under it.
  for (const node of byPath.values())
    if (node.sections.length === 0) node.sections = sections.filter(s => isUnder(s.key, node.path));
  return roots;
}

/** The node with the path and the nodes above it, from the top; empty when there is none. */
export function findPath(tree: TreeNode[], path: string): TreeNode[] {
  for (const node of tree) {
    if (samePath(node.path, path)) return [node];
    if (isUnder(path, node.path)) {
      const below = findPath(node.children, path);
      if (below.length > 0) return [node, ...below];
    }
  }
  return [];
}

/** The part of a section's name before the last colon, e.g. Mail for Mail:Smtp. */
export const namespaceOf = (key: string) => {
  const cut = key.lastIndexOf(':');
  return cut < 0 ? '' : key.slice(0, cut);
};
