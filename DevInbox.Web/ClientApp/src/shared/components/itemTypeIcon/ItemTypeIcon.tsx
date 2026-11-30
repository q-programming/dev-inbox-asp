import { ItemType } from '@api';
import AssignmentOutlinedIcon from '@mui/icons-material/AssignmentOutlined';
import BoltIcon from '@mui/icons-material/Bolt';
import BugReportOutlinedIcon from '@mui/icons-material/BugReportOutlined';
import EditNoteIcon from '@mui/icons-material/EditNote';
import EmojiEventsOutlinedIcon from '@mui/icons-material/EmojiEventsOutlined';
import ErrorOutlineIcon from '@mui/icons-material/ErrorOutlineOutlined';
import MenuBookOutlinedIcon from '@mui/icons-material/MenuBookOutlined';
import TaskOutlinedIcon from '@mui/icons-material/TaskOutlined';
import Box from '@mui/material/Box';
import { SvgIconProps } from '@mui/material/SvgIcon';
import { useTheme } from '@mui/material';
import { ComponentType } from 'react';

interface IItemTypeIcon {
  itemType?: ItemType;
  size?: number;
}

interface IconSpec {
  icon: ComponentType<SvgIconProps>;
}

const ICON_BY_TYPE: Partial<Record<ItemType, IconSpec>> = {
  [ItemType.Bug]: { icon: BugReportOutlinedIcon },
  [ItemType.Task]: { icon: TaskOutlinedIcon },
  [ItemType.UserStory]: { icon: MenuBookOutlinedIcon },
  [ItemType.Feature]: { icon: EmojiEventsOutlinedIcon },
  [ItemType.Epic]: { icon: BoltIcon },
  [ItemType.Issue]: { icon: ErrorOutlineIcon },
  [ItemType.WorkItem]: { icon: AssignmentOutlinedIcon },
  [ItemType.Note]: { icon: EditNoteIcon },
};

/** True when the type has a dedicated icon, so callers can fall back to something else. */
export const hasItemTypeIcon = (itemType?: ItemType): boolean =>
  itemType === ItemType.PR || (itemType !== undefined && itemType in ICON_BY_TYPE);

/**
 * Icon identifying the kind of inbox item (PR, bug, user story, …) independent of where it was
 * synced from. Pull requests use the bundled git-pull-request svg; everything else a Material icon.
 */
const ItemTypeIcon = ({ itemType, size = 16 }: IItemTypeIcon) => {
  const theme = useTheme();

  if (itemType === ItemType.PR) {
    return (
      <Box
        component="img"
        src="/git-pull-request.svg"
        alt={ItemType.PR}
        data-testid="item-type-icon"
        data-item-type={itemType}
        sx={{
          width: size,
          height: size,
          filter: theme.palette.mode === 'dark' ? 'invert(1) brightness(2)' : 'none',
          opacity: 1,
        }}
      />
    );
  }

  const spec = itemType ? ICON_BY_TYPE[itemType] : undefined;
  if (!spec) {
    return null;
  }

  const Icon = spec.icon;
  return (
    <Icon
      data-testid="item-type-icon"
      data-item-type={itemType}
      titleAccess={itemType}
      sx={{ fontSize: size + 2, color: 'text.primary' }}
    />
  );
};

export default ItemTypeIcon;
