import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderWithProviders } from '@test/renderWithProviders';
import { SyncResultDto } from '@api';
import LastSyncDetails from './LastSyncDetails';

const result = (overrides: Partial<SyncResultDto> = {}): SyncResultDto => ({
  at: new Date('2026-12-16T10:00:00Z'),
  added: 1,
  updated: 2,
  closed: 4,
  ...overrides,
});

describe('LastSyncDetails', () => {
  it('is collapsed by default and expands on toggle', async () => {
    const user = userEvent.setup();
    renderWithProviders(<LastSyncDetails result={result()} testId="sync" />);

    expect(screen.queryByTestId('sync-content')).toBeNull();
    await user.click(screen.getByTestId('sync-toggle'));
    expect(screen.getByText('1 added, 2 updated, 4 closed')).toBeInTheDocument();
  });

  it('shows "No changes" for an empty successful sync and no error', async () => {
    const user = userEvent.setup();
    renderWithProviders(<LastSyncDetails result={result({ added: 0, updated: 0, closed: 0 })} testId="sync" />);

    await user.click(screen.getByTestId('sync-toggle'));
    expect(screen.getByText('No changes')).toBeInTheDocument();
    expect(screen.queryByTestId('sync-error')).toBeNull();
  });

  it('shows the plain-text error next to the counts', async () => {
    const user = userEvent.setup();
    renderWithProviders(<LastSyncDetails result={result({ error: 'token rejected (401)' })} testId="sync" />);

    await user.click(screen.getByTestId('sync-toggle'));
    expect(screen.getByTestId('sync-error')).toHaveTextContent('token rejected (401)');
  });

  it('says no sync has completed yet when there is no result', async () => {
    const user = userEvent.setup();
    renderWithProviders(<LastSyncDetails testId="sync" />);

    await user.click(screen.getByTestId('sync-toggle'));
    expect(screen.getByText('No sync has completed yet.')).toBeInTheDocument();
  });
});
