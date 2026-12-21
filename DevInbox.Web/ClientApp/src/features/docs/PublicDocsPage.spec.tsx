import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import PublicDocsPage from './PublicDocsPage';

describe('PublicDocsPage', () => {
  it('should reuse the shared landing header', async () => {
    renderWithProviders(<PublicDocsPage />);
    expect(screen.getAllByTestId('landing-header')).toHaveLength(1);
    expect(await screen.findByRole('heading', { level: 1 })).toBeTruthy();
  });
});
