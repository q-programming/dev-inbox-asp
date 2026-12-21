import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import IntegrationsPage from './IntegrationsPage';

describe('IntegrationsPage', () => {
  it('should render the landing header', () => {
    renderWithProviders(<IntegrationsPage />);
    expect(screen.getByTestId('landing-header')).toBeTruthy();
  });

  it('should state that the integrations are strictly read-only', () => {
    renderWithProviders(<IntegrationsPage />);
    expect(screen.getByTestId('read-only-banner').textContent).toContain('Strictly read-only');
  });

  it('should list GitHub and Azure DevOps with their actions', () => {
    renderWithProviders(<IntegrationsPage />);
    expect(screen.getByTestId('integration-Github').textContent).toContain('pull requests');
    expect(screen.getByTestId('integration-Ado').textContent).toContain('work items');
  });
});
