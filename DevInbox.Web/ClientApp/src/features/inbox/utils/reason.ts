import { InboxReason, ItemSource, ItemStatus, ItemType } from '@api';
import type { ChipProps } from '@mui/material/Chip';

/** Human readable label for an inbox reason, used in badge chips across the inbox feature. */
export const translateInboxReason = (reason?: InboxReason): string => {
  switch (reason) {
    case InboxReason.Assigned:
      return 'Assigned to me';
    case InboxReason.Mentioned:
      return 'Mentioned';
    case InboxReason.ReviewRequested:
      return 'Review requested';
    case InboxReason.Authored:
      return 'Authored by me';
    case InboxReason.FollowUp:
      return 'Follow up';
    case InboxReason.Note:
      return 'Note';
    default:
      return '';
  }
};

/** Maps an inbox reason to the chip colour that best conveys its intent. */
export const REASON_CHIP_COLOR: Partial<Record<InboxReason, ChipProps['color']>> = {
  [InboxReason.ReviewRequested]: 'success',
  [InboxReason.Assigned]: 'info',
  [InboxReason.Mentioned]: 'warning',
  [InboxReason.Note]: 'warning',
  [InboxReason.Authored]: 'default',
  [InboxReason.FollowUp]: 'default',
};

export const STATE_CHIP_COLOR: Partial<Record<string, ChipProps['color']>> = {
  ["open"]: 'info',
  ["merged"]: 'success',
  ["closed"]: 'warning',
  ["draft"]: 'default',
};

/** Maps an ADO work item state (case-insensitive) to the chip colour that best conveys its intent. */
export const ADO_STATE_CHIP_COLOR: Partial<Record<string, ChipProps['color']>> = {
  ["new"]: 'info',
  ["active"]: 'info',
  ["resolved"]: 'success',
  ["closed"]: 'success',
  ["done"]: 'success',
  ["removed"]: 'default',
};

/** Human readable label for an item source, used in filter chips. */
export const translateItemSource = (source?: ItemSource): string => {
  switch (source) {
    case ItemSource.Github:
      return 'GitHub';
    case ItemSource.Ado:
      return 'Azure DevOps';
    case ItemSource.Note:
      return 'Notes';
    default:
      return '';
  }
};

/** Human readable label for an item status, used in filter chips. */
export const translateItemStatus = (status?: ItemStatus): string => {
  switch (status) {
    case ItemStatus.ToDo:
      return 'To Do';
    case ItemStatus.Saved:
      return 'Saved';
    case ItemStatus.Done:
      return 'Done';
    case ItemStatus.Pinned:
      return 'Pinned';
    case ItemStatus.Closed:
      return 'Closed';
    case ItemStatus.NeedsAttention:
      return 'Needs attention';
    case ItemStatus.Stale:
      return 'Stale';
    default:
      return '';
  }
};

/** Human readable label for an item type, used in detail panel headers. */
export const translateItemType = (itemType?: ItemType): string => {
  switch (itemType) {
    case ItemType.PR:
      return 'Pull request';
    case ItemType.Issue:
      return 'Issue';
    case ItemType.WorkItem:
      return 'Work item';
    case ItemType.Bug:
      return 'Bug';
    case ItemType.Task:
      return 'Task';
    case ItemType.UserStory:
      return 'User story';
    case ItemType.Feature:
      return 'Feature';
    case ItemType.Epic:
      return 'Epic';
    case ItemType.Note:
      return 'Note';
    default:
      return '';
  }
};
