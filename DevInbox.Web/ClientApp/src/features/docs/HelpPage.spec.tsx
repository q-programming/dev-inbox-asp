import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import HelpPage from './HelpPage';

describe('HelpPage', () => {
  it('should render the user guide', async () => {
    renderWithProviders(<HelpPage />);
    expect(await screen.findByTestId('docs-guide')).toBeTruthy();
  });
});
