import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import { useI18n } from '../../i18n/I18nContext';

const LoadError = ({ onRetry }: { onRetry: () => void }) => {
  const { t } = useI18n();
  return <Alert severity="error" action={<Button color="inherit" size="small" onClick={onRetry}>{t.tryAgain}</Button>}>{t.loadError}</Alert>;
};

export default LoadError;
