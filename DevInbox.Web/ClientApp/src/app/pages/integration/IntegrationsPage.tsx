import Box from '@mui/material/Box';
import Container from '@mui/material/Container';
import Typography from '@mui/material/Typography';
import Footer from '@app/common/footer/Footer';
import LandingHeader from '@app/pages/shared/LandingHeader';
import IntegrationInfoCard, { type IIntegrationInfo } from './components/IntegrationInfoCard';
import ReadOnlyBanner from './components/ReadOnlyBanner';

const INTEGRATIONS: IIntegrationInfo[] = [
  {
    id: 'Github',
    name: 'GitHub',
    description: 'Connect with GitHub OAuth or a personal access token.',
    actions: [
      'Sync pull requests you authored, review, are assigned to or are mentioned in',
      'View pull request details: description, reviewers, checks and comments',
      'Detect changes since your last sync and surface them in your inbox',
      'Open the original pull request on GitHub',
    ],
  },
  {
    id: 'Ado',
    name: 'Azure DevOps',
    description: 'Connect to one or more organizations with a personal access token.',
    actions: [
      'Sync work items (bugs, tasks, user stories) assigned to or involving you',
      'Sync pull requests you authored or review across your projects',
      'View work item and pull request details, comments and discussion threads',
      'Resolve linked work items and pull requests',
      'Open the original item in Azure DevOps',
    ],
  },
];

/** Public page describing the supported integrations and what Dev Inbox does with them. */
const IntegrationsPage = () => (
  <Box
    data-testid="integrations-page"
    sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column' }}
  >
    <LandingHeader />
    <Container maxWidth="md" sx={{ py: 6, flexGrow: 1 }}>
      <Typography variant="h3" component="h1" sx={{ fontWeight: 700, mb: 1 }}>
        Integrations
      </Typography>
      <Typography variant="body1" color="text.secondary" sx={{ mb: 4 }}>
        Dev Inbox pulls the work that needs your attention from the tools you already use into one
        inbox.
      </Typography>

      <ReadOnlyBanner />

      <Box sx={{ display: 'grid', gap: 3, gridTemplateColumns: '1fr' }}>
        {INTEGRATIONS.map((integration) => (
          <IntegrationInfoCard key={integration.id} {...integration} />
        ))}
      </Box>
    </Container>
    <Footer />
  </Box>
);

export default IntegrationsPage;
