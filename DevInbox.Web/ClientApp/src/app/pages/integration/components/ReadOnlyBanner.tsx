import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import LockOutlinedIcon from '@mui/icons-material/LockOutlined';

/** Prominent notice that Dev Inbox never writes back to the connected services. */
const ReadOnlyBanner = () => (
  <Box
    data-testid="read-only-banner"
    sx={{
      display: 'flex',
      flexDirection: { xs: 'column', sm: 'row' },
      gap: 2,
      p: 3,
      mb: 4,
      borderRadius: 2,
      border: 1,
      borderColor: 'primary.main',
      bgcolor: 'action.hover',
    }}
  >
    <LockOutlinedIcon color="primary" sx={{ fontSize: 40 }} />
    <Box>
      <Typography variant="h5" component="h2" sx={{ fontWeight: 700, mb: 0.5 }}>
        Strictly read-only
      </Typography>
      <Typography variant="body1">
        Dev Inbox never changes anything in GitHub or Azure DevOps. No comments, reviews, status
        changes or edits are written back. Your personal overlays — notes and saved views — stay
        local to Dev Inbox.
      </Typography>
    </Box>
  </Box>
);

export default ReadOnlyBanner;
