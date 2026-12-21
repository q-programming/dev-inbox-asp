import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import ReadOnlyBanner from './ReadOnlyBanner';

describe('ReadOnlyBanner', () => {
  it('should state that nothing is written back to the services', () => {
    renderWithProviders(<ReadOnlyBanner />);
    expect(screen.getByRole('heading', { name: 'Strictly read-only' })).toBeTruthy();
    expect(screen.getByTestId('read-only-banner').textContent).toContain('never changes anything');
  });
});
