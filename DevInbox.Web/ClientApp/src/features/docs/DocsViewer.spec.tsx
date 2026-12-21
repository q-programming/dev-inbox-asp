import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { renderWithProviders } from '@test/renderWithProviders';
import DocsViewer from './DocsViewer';

vi.mock('./docsContent', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./docsContent')>()),
  loadDoc: vi.fn(),
}));

import { loadDoc } from './docsContent';

describe('DocsViewer', () => {
  beforeEach(() => {
    vi.mocked(loadDoc).mockResolvedValue(
      '# Title\n\n## Section\n\nSee [inbox](/inbox) and [site](https://example.com).',
    );
  });

  it('should show a spinner until the document is loaded', () => {
    renderWithProviders(<DocsViewer doc="guide" />);
    expect(screen.getByRole('progressbar')).toBeTruthy();
  });

  it('should render markdown headings with slug ids', async () => {
    renderWithProviders(<DocsViewer doc="guide" />);
    const heading = await screen.findByRole('heading', { level: 2, name: 'Section' });
    expect(heading.id).toBe('section');
    expect(screen.getByTestId('docs-guide')).toBeTruthy();
  });

  it('should render internal links as router links and external ones as plain links', async () => {
    renderWithProviders(<DocsViewer doc="guide" />);
    expect((await screen.findByRole('link', { name: 'inbox' })).getAttribute('href')).toBe(
      '/inbox',
    );
    expect(screen.getByRole('link', { name: 'site' }).getAttribute('href')).toBe(
      'https://example.com',
    );
  });
});
