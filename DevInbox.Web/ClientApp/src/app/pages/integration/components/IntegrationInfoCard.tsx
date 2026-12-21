import Box from '@mui/material/Box';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemIcon from '@mui/material/ListItemIcon';
import ListItemText from '@mui/material/ListItemText';
import Typography from '@mui/material/Typography';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutlined';
import IntegrationIcon from '@shared/components/integrationIcon/IntegrationIcon';

export interface IIntegrationInfo {
  id: string;
  name: string;
  description: string;
  actions: string[];
}

/** Describes one supported integration and the read-only actions it offers. */
const IntegrationInfoCard = ({ id, name, description, actions }: IIntegrationInfo) => (
  <Card variant="outlined" data-testid={`integration-${id}`}>
    <CardContent>
      <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, mb: 1 }}>
        <IntegrationIcon integration={id} size={32} />
        <Typography variant="h5" component="h2" sx={{ fontWeight: 600 }}>
          {name}
        </Typography>
      </Box>
      <Typography variant="body2" color="text.secondary">
        {description}
      </Typography>
      <Typography variant="subtitle2" sx={{ mt: 2 }}>
        Available actions (read-only)
      </Typography>
      <List dense disablePadding>
        {actions.map((action) => (
          <ListItem key={action} disableGutters alignItems="flex-start">
            <ListItemIcon sx={{ minWidth: 32, mt: 0.5 }}>
              <CheckCircleOutlineIcon fontSize="small" color="primary" />
            </ListItemIcon>
            <ListItemText primary={action} />
          </ListItem>
        ))}
      </List>
    </CardContent>
  </Card>
);

export default IntegrationInfoCard;
