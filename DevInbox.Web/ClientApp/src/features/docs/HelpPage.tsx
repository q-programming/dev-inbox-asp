import Box from '@mui/material/Box';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import DocsViewer from './DocsViewer';

/** Full user guide for signed-in users, rendered inside the app shell. */
const HelpPage = () => (
  <Box sx={{ height: '100%', overflow: 'auto', px: { xs: 2, md: 4 }, py: 3 }}>
    <Box sx={{ maxWidth: 860, mx: 'auto' }}>
      <Card variant="outlined">
        <CardContent sx={{ p: { xs: 2, md: 4 } }}>
          <DocsViewer doc="guide" />
        </CardContent>
      </Card>
    </Box>
  </Box>
);

export default HelpPage;
