import Alert from '@mui/material/Alert';

/** What the API answered, one line each. */
const Errors = ({ messages }: { messages: string[] }) => messages.length === 0 ? null : (
  <Alert severity="error">{messages.map((m, i) => <div key={i}>{m}</div>)}</Alert>
);

export default Errors;
