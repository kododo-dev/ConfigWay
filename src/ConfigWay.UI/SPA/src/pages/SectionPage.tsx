import { useMemo } from 'react';
import { useParams } from 'react-router-dom';
import ToWayRoot from '../components/common/ToWayRoot';
import SettingsView from '../components/settings/SettingsView';
import { useSections } from '../context/SectionsContext';
import { buildTree, findPath } from '../utils/tree';

/** A section, a group inside one, or a part of the names (Mail in Mail:Smtp) with all the sections under it. */
const SectionPage = () => {
  const { sectionKey } = useParams<{ sectionKey: string }>();
  const { sections, loading, error } = useSections();
  const key = sectionKey ?? '';
  const trail = useMemo(() => findPath(buildTree(sections), key), [sections, key]);
  const node = trail.at(-1);

  if (!node && !loading && !error) return <ToWayRoot />;
  return (
    <SettingsView
      key={key}
      title={node?.name ?? ''}
      trail={trail.slice(0, -1).map(n => ({ name: n.name, path: n.path }))}
      sections={node?.sections ?? []}
    />
  );
};

export default SectionPage;
