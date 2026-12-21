import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import IntegrationInfoCard from './IntegrationInfoCard';

const renderCard = () =>
  renderWithProviders(
    <IntegrationInfoCard
      id="Github"
      name="GitHub"
      description="Connect with OAuth."
      actions={['Sync pull requests', 'Open on GitHub']}
    />,
  );

describe('IntegrationInfoCard', () => {
  it('should render the integration name and description', () => {
    renderCard();
    expect(screen.getByRole('heading', { name: 'GitHub' })).toBeTruthy();
    expect(screen.getByText('Connect with OAuth.')).toBeTruthy();
  });

  it('should list every available action', () => {
    renderCard();
    expect(screen.getByText('Sync pull requests')).toBeTruthy();
    expect(screen.getByText('Open on GitHub')).toBeTruthy();
    expect(screen.getAllByRole('listitem')).toHaveLength(2);
  });
});
