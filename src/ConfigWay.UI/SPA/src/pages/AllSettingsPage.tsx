import SettingsView from '../components/settings/SettingsView';
import { useSections } from '../context/SectionsContext';
import { useI18n } from '../i18n/I18nContext';

const AllSettingsPage = () => {
  const { sections } = useSections();
  const { t } = useI18n();
  return <SettingsView title={t.allSettingsTitle} sections={sections} groupByNamespace />;
};

export default AllSettingsPage;
