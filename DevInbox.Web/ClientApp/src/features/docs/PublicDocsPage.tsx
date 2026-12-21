import Box from '@mui/material/Box';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import Container from '@mui/material/Container';
import LandingHeader from '@app/pages/shared/LandingHeader';
import Footer from '@app/common/footer/Footer.tsx';
import DocsViewer from './DocsViewer';

/** Short public documentation (overview + FAQ) rendered inside the shared landing chrome. */
const PublicDocsPage = () => (
  <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column', bgcolor: 'background.default' }}>
    <LandingHeader />
    <Container maxWidth="md" sx={{ py: 4, flexGrow: 1 }}>
      <Card variant="outlined">
        <CardContent sx={{ p: { xs: 2, md: 4 } }}>
          <DocsViewer doc="public" />
        </CardContent>
      </Card>
    </Container>
    <Footer />
  </Box>
);

export default PublicDocsPage;
