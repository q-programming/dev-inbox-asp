import { memo, useState } from 'react';
import Box from '@mui/material/Box';
import Collapse from '@mui/material/Collapse';
import IconButton from '@mui/material/IconButton';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import ExpandMoreIcon from '@mui/icons-material/ExpandMore';
import { SyncResultDto } from '@api';

/** One-line summary, e.g. "1 added, 2 updated, 4 closed" (or "No changes"). */
const summarize = (result: SyncResultDto): string => {
  const parts = [
    result.added > 0 && `${result.added} added`,
    result.updated > 0 && `${result.updated} updated`,
    result.closed > 0 && `${result.closed} closed`,
  ].filter(Boolean);
  return parts.length > 0 ? parts.join(', ') : 'No changes';
};

/** Collapsed-by-default technical detail of an integration's last sync. */
const LastSyncDetails = memo(({ result, testId }: { result?: SyncResultDto; testId: string }) => {
  const [open, setOpen] = useState(false);
  return (
    <Box data-testid={testId}>
      <Stack direction="row" sx={{ alignItems: 'center' }}>
        <Typography variant="caption" sx={{ color: 'text.secondary', flex: 1 }}>
          Last sync details
        </Typography>
        <IconButton
          size="small"
          aria-label={open ? 'Hide last sync details' : 'Show last sync details'}
          aria-expanded={open}
          onClick={() => setOpen((value) => !value)}
          data-testid={`${testId}-toggle`}
          sx={{ transform: open ? 'rotate(180deg)' : 'none', transition: 'transform 0.2s' }}
        >
          <ExpandMoreIcon fontSize="small" />
        </IconButton>
      </Stack>
      <Collapse in={open} unmountOnExit>
        <Stack spacing={0.25} data-testid={`${testId}-content`}>
          {result ? (
            <>
              <Typography variant="body2">{new Date(result.at).toLocaleString()}</Typography>
              <Typography variant="body2">{summarize(result)}</Typography>
            </>
          ) : (
            <Typography variant="body2">No sync has completed yet.</Typography>
          )}
          {result?.error && (
            <Typography variant="body2" sx={{ color: 'error.main' }} data-testid={`${testId}-error`}>
              {result.error}
            </Typography>
          )}
        </Stack>
      </Collapse>
    </Box>
  );
});
LastSyncDetails.displayName = 'LastSyncDetails';

export default LastSyncDetails;
