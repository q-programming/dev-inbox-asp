import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { ItemType } from '@api';
import { renderWithProviders } from '@test/renderWithProviders';
import ItemTypeIcon, { hasItemTypeIcon } from './ItemTypeIcon';

describe('ItemTypeIcon', () => {
  it('renders the pull request svg for PRs', () => {
    renderWithProviders(<ItemTypeIcon itemType={ItemType.PR} />);

    expect(screen.getByRole('img').getAttribute('src')).toContain('git-pull-request.svg');
  });

  it.each([ItemType.Bug, ItemType.Task, ItemType.UserStory, ItemType.Feature, ItemType.Epic, ItemType.WorkItem])(
    'renders a material icon for %s',
    (itemType) => {
      renderWithProviders(<ItemTypeIcon itemType={itemType} />);

      expect(screen.getByTestId('item-type-icon').getAttribute('data-item-type')).toBe(itemType);
    },
  );

  it('renders nothing for a missing type', () => {
    renderWithProviders(<ItemTypeIcon />);

    expect(screen.queryByTestId('item-type-icon')).toBeNull();
    expect(hasItemTypeIcon(undefined)).toBe(false);
  });
});
