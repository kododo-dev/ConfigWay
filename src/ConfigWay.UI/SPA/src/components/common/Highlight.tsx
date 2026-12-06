import Box from '@mui/material/Box';

interface HighlightProps {
  text: string;
  query: string;
}

/** The text with what was searched for marked. */
const Highlight = ({ text, query }: HighlightProps) => {
  if (!query.trim()) return <>{text}</>;

  const escaped = query.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  return (
    <>
      {text.split(new RegExp(`(${escaped})`, 'gi')).map((part, i) => part.toLowerCase() === query.toLowerCase()
        ? <Box key={i} component="mark" sx={{ bgcolor: 'action.selected', color: 'inherit', borderRadius: '3px' }}>{part}</Box>
        : <span key={i}>{part}</span>)}
    </>
  );
};

export default Highlight;
